using UnityEngine;

namespace KSL
{
    internal sealed partial class Computer
    {
        FlightCamera chase;
        FlightCamera.Modes previousMode;
        float previousPitch, previousHeading, previousDistance;

        void ReleaseCamera()
        {
            if (chase == null) return;
            if (FlightCamera.fetch == chase && chase.mode == FlightCamera.Modes.FREE)
            {
                FlightCamera.SetModeImmediate(previousMode);
                FlightCamera.CamHdg = previousHeading;
                FlightCamera.CamPitch = previousPitch;
                chase.SetDistanceImmediate(previousDistance);
            }
            chase = null;
        }

        void LateUpdate()
        {
            var camera = FlightCamera.fetch;
            if (Current?.ChaseCamera != true || vessel == null || vessel != FlightGlobals.ActiveVessel ||
                vessel.packed || camera == null || MapView.MapIsEnabled || CameraManager.Instance == null ||
                CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight)
            {
                ReleaseCamera();
                return;
            }
            if (camera.mainCamera == null) return;
            if (chase != camera)
            {
                chase = camera;
                previousMode = camera.mode;
                previousHeading = FlightCamera.CamHdg;
                previousPitch = FlightCamera.CamPitch;
                previousDistance = camera.Distance;
                FlightCamera.SetModeImmediate(FlightCamera.Modes.FREE);
                camera.SetDistanceImmediate(10.5f);
                FlightCamera.CamPitch = .17f;
            }

            // Keep the horizon level through flips. Ignore lateral drift on touchdown.
            Vector3 up = vessel.upAxis;
            Vector3 travel = Vector3.ProjectOnPlane(vessel.srf_velocity, up);
            float speed = travel.magnitude;
            if (speed < 6f) return;
            Vector3 forward = Vector3.ProjectOnPlane(camera.mainCamera.transform.forward, up);
            float turn = Vector3.SignedAngle(forward, travel, up);
            float blend = 1f - Mathf.Exp(-Time.deltaTime * 13f);
            FlightCamera.CamHdg += Mathf.Clamp(turn * blend, -240f * Time.deltaTime, 240f * Time.deltaTime) * Mathf.Deg2Rad;
            float pitch = .16f - .48f * Mathf.Atan2((float)vessel.verticalSpeed, speed);
            FlightCamera.CamPitch = Mathf.Lerp(FlightCamera.CamPitch, Mathf.Clamp(pitch, .07f, .64f), blend);
        }
    }
}
