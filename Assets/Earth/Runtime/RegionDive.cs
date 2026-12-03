using System;
using System.Collections.Generic;
using Earth.Contracts.Render;
using Earth.Geo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;

namespace Earth.Unity
{
    public enum DiveState
    {
        Globe,
        Diving,
        Region,
        Rising,
    }

    /// <summary>
    /// The way from the globe into a country's region stage and back, on one reversible time line: fly down along
    /// <see cref="DivePath"/> while the slab rises, plunge into it while the screen turns white, then (globe off, slab on
    /// the stage) pull back to the stage view while the white clears; the white holds until the buildings are loaded
    /// (<see cref="RegionView.Ready"/>). Leaving plays the same time line backwards.
    /// On the stage, left drag moves around the slab; Esc leaves.
    /// </summary>
    public sealed class RegionDive : MonoBehaviour
    {
        public const float DiveSeconds = 1.5f;
        public const float PlungeSeconds = 0.4f;
        public const float RevealSeconds = 0.4f;
        public const float Seconds = DiveSeconds + PlungeSeconds + RevealSeconds;

        /// <summary>Closest stage camera distance (stage units) and the reveal's starting distance.</summary>
        public const float MinStageDistance = 6f;

        /// <summary>How far the wheel can zoom out, as a multiple of the overview distance.</summary>
        public const float MaxZoomOut = 1.5f;

        private static readonly Color StageBackground = new Color32(0x2B, 0x3A, 0x55, 255);

        private Camera _camera;
        private OrbitCamera _orbit;
        private RegionView _view;
        private GameObject _globe;
        private CellMap _cells;
        private Material _globeMaterial;
        private Action<float> _fade;
        private Color _globeBackground;
        private Vector3 _start;
        private Vector3 _centre;
        private float _endDistance;
        private (Vector3 Position, Quaternion Rotation) _endPose;
        private Bounds _bounds;
        private float _globeNear;
        private float _globeFar;
        private Vector3 _focus;
        private float _distance;
        private float _overviewDistance;
        private float _t;
        private float _enteredAt;

        private DiveState _state;
        private bool _panBlocked;

        /// <summary>Set by the owner: true for a screen point covered by a window, so drags and the wheel there do not move the stage.</summary>
        public Func<Vector2, bool> Blocked;

        /// <summary>Set by the owner: called on Esc; returns true when it closed something (a window), so Esc does not leave the stage.</summary>
        public Func<bool> EscapeHandled;

        /// <summary>Raised whenever <see cref="State"/> changes.</summary>
        public event Action<DiveState> StateChanged;

        public DiveState State
        {
            get => _state;
            private set
            {
                _state = value;
                StateChanged?.Invoke(value);
            }
        }

        /// <summary>Final globe camera distance: 3.5 x the radius of a disc of the cell's area.</summary>
        public static float EndDistance(CellMap cells, string regionId)
        {
            return 1.4f * RegionSlab.HalfAngle(cells, regionId);
        }

        /// <summary>Stage camera looking north at the focus, 55 degrees down.</summary>
        public static (Vector3 Position, Quaternion Rotation) StagePose(Vector3 focus, float distance)
        {
            var pitch = DivePath.Pitch * Mathf.Deg2Rad;
            var position = focus + new Vector3(0f, Mathf.Sin(pitch), -Mathf.Cos(pitch)) * distance;
            return (position, Quaternion.LookRotation(focus - position, Vector3.up));
        }

        /// <summary>
        /// Focus and distance at which the whole stage (bounds) fits in the view, with some margin: the depth seen at
        /// 55 degrees against the vertical field of view, the width against the horizontal one.
        /// </summary>
        public static (Vector3 Focus, float Distance) Overview(Bounds bounds, float fieldOfView, float aspect)
        {
            var tanHalf = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            var depth = bounds.extents.z * Mathf.Sin(DivePath.Pitch * Mathf.Deg2Rad) / tanHalf;
            var width = bounds.extents.x / (tanHalf * aspect);
            var focus = new Vector3(bounds.center.x, 0f, bounds.center.z);
            return (focus, Mathf.Max(MinStageDistance, 1.25f * Mathf.Max(depth, width)));
        }

        /// <param name="fade">Sets the white cover, 0 = clear, 1 = all white.</param>
        public void Init(Camera camera, OrbitCamera orbit, RegionView view, GameObject globe, CellMap cells, Material globeMaterial, Action<float> fade)
        {
            _camera = camera;
            _orbit = orbit;
            _view = view;
            _globe = globe;
            _cells = cells;
            _globeMaterial = globeMaterial;
            _fade = fade;
            _globeBackground = camera.backgroundColor;
            _globeNear = camera.nearClipPlane;
            _globeFar = camera.farClipPlane;
        }

        /// <summary>Starts into the clicked cell's region view of these cells; ignored unless the globe is shown.</summary>
        public void Enter(string regionId, IReadOnlyCollection<string> territory, IRenderView world)
        {
            if (State != DiveState.Globe)
            {
                return;
            }

            _start = _camera.transform.position;
            _centre = RegionSlab.Centre(_cells, regionId);
            _endDistance = EndDistance(_cells, regionId);
            _endPose = DivePath.Evaluate(_start, _centre, 1f, _endDistance);
            _orbit.enabled = false;
            _view.Show(_cells, territory, regionId, world, _globeMaterial);
            _bounds = _view.StageBounds;
            (_focus, _overviewDistance) = Overview(_bounds, _camera.fieldOfView, _camera.aspect);
            _distance = _overviewDistance;
            _t = 0f;
            _enteredAt = Time.realtimeSinceStartup;
            State = DiveState.Diving;
        }

        /// <summary>Starts back to the globe; ignored unless the region view is shown.</summary>
        public void Exit()
        {
            if (State == DiveState.Region)
            {
                State = DiveState.Rising;
            }
        }

        public void Advance(float seconds)
        {
            if (State != DiveState.Diving && State != DiveState.Rising)
            {
                return;
            }

            var t = _t + (State == DiveState.Diving ? seconds : -seconds);
            if (State == DiveState.Diving && !_view.Ready)
            {
                // Stay all white until the buildings stand.
                t = Mathf.Min(t, DiveSeconds + PlungeSeconds);
            }

            _t = Mathf.Clamp(t, 0f, Seconds);
            Place();
            if (_t >= Seconds)
            {
                if (State == DiveState.Diving)
                {
                    // Graphics stage 4 measurement: how long the white held for loading, and what it costs.
                    Debug.Log($"들어가기 {_view.RegionId}: {Time.realtimeSinceStartup - _enteredAt - Seconds:F2}초 더 기다림, "
                        + $"그래픽 메모리 {Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576}MB, {_view.Describe()}");
                }

                State = DiveState.Region;
            }
            else if (_t <= 0f)
            {
                _view.Hide();
                _orbit.enabled = true;
                State = DiveState.Globe;
            }
        }

        /// <summary>Wheel zoom on the stage: each step in brings the camera 10% closer, out 10% farther, within limits.</summary>
        public void Zoom(float stepsIn)
        {
            _distance = Mathf.Clamp(_distance * Mathf.Pow(0.9f, stepsIn), MinStageDistance, MaxZoomOut * _overviewDistance);
            Place();
            _view.Focus(_focus);
        }

        /// <summary>Moves the stage focus by a stage-space offset, kept over the slab.</summary>
        public void Pan(Vector3 offset)
        {
            var focus = _focus + offset;
            _focus = new Vector3(Mathf.Clamp(focus.x, _bounds.min.x, _bounds.max.x), 0f, Mathf.Clamp(focus.z, _bounds.min.z, _bounds.max.z));
            Place();
            _view.Focus(_focus);
        }

        /// <summary>Moves the stage focus to a cell of the shown territory; false (camera unchanged) when it is not on the stage.</summary>
        public bool LookAt(string regionId)
        {
            if (State != DiveState.Region || !_view.TryStagePoint(regionId, out var at))
            {
                return false;
            }

            Pan(at - _focus);
            return true;
        }

        private void Place()
        {
            var staged = _t > DiveSeconds + PlungeSeconds;
            if (staged == _globe.activeSelf)
            {
                // The white point was crossed: swap the globe and the stage.
                _globe.SetActive(!staged);
                if (staged)
                {
                    _view.PlaceOnStage();
                }

                _camera.backgroundColor = staged ? StageBackground : _globeBackground;
                _camera.nearClipPlane = staged ? 0.1f : _globeNear;
                _camera.farClipPlane = staged ? 10f * MaxZoomOut * _overviewDistance : _globeFar;
            }

            Vector3 position;
            Quaternion rotation;
            if (_t <= DiveSeconds)
            {
                var s = _t / DiveSeconds;
                (position, rotation) = DivePath.Evaluate(_start, _centre, s, _endDistance);
                _view.PlaceOnGlobe(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, s)));
                _fade(0f);
            }
            else if (!staged)
            {
                var u = (_t - DiveSeconds) / PlungeSeconds;
                (position, rotation) = _endPose;
                position += rotation * Vector3.forward * (_endDistance * 0.9f * Mathf.SmoothStep(0f, 1f, u));
                _view.PlaceOnGlobe(1f);
                _fade(u);
            }
            else
            {
                var u = (_t - DiveSeconds - PlungeSeconds) / RevealSeconds;
                // From close over the clicked cell (the stage origin) back to the current view.
                var e = Mathf.SmoothStep(0f, 1f, u);
                (position, rotation) = StagePose(Vector3.Lerp(Vector3.zero, _focus, e), Mathf.Lerp(MinStageDistance, _distance, e));
                _fade(1f - u);
            }

            _camera.transform.SetPositionAndRotation(position, rotation);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !(EscapeHandled != null && EscapeHandled()))
            {
                Exit();
            }

            var mouse = Mouse.current;
            if (State == DiveState.Region && mouse != null)
            {
                var over = Blocked != null && Blocked(mouse.position.ReadValue());
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    _panBlocked = over;
                }

                if (mouse.leftButton.isPressed && !_panBlocked)
                {
                    // The ground roughly follows the pointer at any distance.
                    var delta = mouse.delta.ReadValue() * (_distance / 360f);
                    Pan(new Vector3(-delta.x, 0f, -delta.y));
                }

                var scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0f && !over)
                {
                    Zoom(scroll > 0f ? 1f : -1f);
                }
            }

            Advance(Time.deltaTime);
        }
    }
}
