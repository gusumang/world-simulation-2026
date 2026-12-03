using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Earth.Unity
{
    /// <summary>Orbits the globe at the origin. Left drag turns, the wheel zooms, a left press released within 5 pixels is a click.</summary>
    public sealed class OrbitCamera : MonoBehaviour
    {
        private const float MaxLat = 85f;
        private const float MinDistance = 1.3f;
        private const float MaxDistance = 4.0f;
        private const float ClickPixels = 5f;

        private double _lat;
        private double _lon;
        private float _distance;
        private Vector2 _pressedAt;
        private bool _pressBlocked;

        /// <summary>Set by the owner: true for a screen point covered by a window, so presses and the wheel there do not reach the globe.</summary>
        public Func<Vector2, bool> Blocked;

        /// <summary>Distance from the globe's centre.</summary>
        public float Distance => _distance;

        /// <summary>Screen position of a click.</summary>
        public event Action<Vector2> Clicked;

        /// <summary>Puts the camera above that latitude and longitude, looking at the origin.</summary>
        public void SetView(double lat, double lon, float distance)
        {
            _lat = lat;
            _lon = lon;
            _distance = distance;
            transform.position = GlobePicker.LocalDirection(lat, lon) * distance;
            transform.LookAt(Vector3.zero, Vector3.up);
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            var position = mouse.position.ReadValue();
            if (mouse.leftButton.wasPressedThisFrame)
            {
                _pressedAt = position;
                _pressBlocked = Blocked != null && Blocked(position);
            }
            else if (mouse.leftButton.isPressed && !_pressBlocked)
            {
                // The surface follows the pointer; turning is slower when zoomed in.
                var delta = mouse.delta.ReadValue() * (0.15f * (_distance - 1f));
                SetView(Mathf.Clamp((float)_lat - delta.y, -MaxLat, MaxLat), _lon - delta.x, _distance);
            }

            if (mouse.leftButton.wasReleasedThisFrame && !_pressBlocked && Vector2.Distance(position, _pressedAt) < ClickPixels)
            {
                Clicked?.Invoke(position);
            }

            var scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f && !(Blocked != null && Blocked(position)))
            {
                SetView(_lat, _lon, Mathf.Clamp(_distance * (scroll > 0f ? 0.9f : 1.1f), MinDistance, MaxDistance));
            }
        }
    }
}
