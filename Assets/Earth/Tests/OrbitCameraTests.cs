using NUnit.Framework;
using UnityEngine;

namespace Earth.Unity.Tests
{
    public class OrbitCameraTests
    {
        [Test]
        public void SetView_PutsCameraAboveThePointLookingAtTheCentre()
        {
            var cameraObject = new GameObject("camera");
            try
            {
                var orbit = cameraObject.AddComponent<OrbitCamera>();

                orbit.SetView(30, 20, 3f);

                var expected = GlobePicker.LocalDirection(30, 20) * 3f;
                Assert.Less(Vector3.Distance(expected, cameraObject.transform.position), 1e-4f);
                Assert.Less(Vector3.Angle(cameraObject.transform.forward, -expected), 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
            }
        }
    }
}
