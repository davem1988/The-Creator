using UnityEngine;
using UnityEngine.InputSystem;

namespace GodGame.View
{
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] PlanetView target;
        [SerializeField, Min(0.1f)] float dragSpeed = 1;
        [SerializeField, Range(1.04f, 10)] float initialDistance = 3.15f;
        [SerializeField] bool leftDragOrbits = true;
        [SerializeField, Min(1.002f)] float closestDistance = 1.006f;
        [SerializeField] float surfaceEnter = 1.10f;
        [SerializeField] float surfaceExit = 1.20f;
        float yaw, pitch, distance, desiredDistance;
        float heading, lookPitch, surfaceAltitude, desiredAltitude;
        Vector3 focus = Vector3.back;
        bool surfaceMode, topDown;
        Camera lens;
        Renderer atmosphere;
        bool atmosphereResolved;

        public bool LeftDragOrbits
        {
            get => leftDragOrbits;
            set => leftDragOrbits = value;
        }

        public float Distance => distance;
        public bool SurfaceMode => surfaceMode;
        public bool TopDown => topDown;

        void Awake() => lens = GetComponent<Camera>();

        void OnEnable() => ResetView();

        public void ResetView()
        {
            yaw = pitch = 0;
            distance = desiredDistance = initialDistance;
            surfaceMode = topDown = false;
            SetAtmosphereVisible(true);
            RestoreOrbitSky();
            PositionCamera();
        }

        public void Orbit(float horizontal, float vertical)
        {
            yaw = (yaw + horizontal) % 360;
            pitch = Mathf.Clamp(pitch + vertical, -89f, 89f);
        }

        public void Zoom(float steps)
        {
            if (surfaceMode)
            {
                float rate = steps < 0f ? 0.32f : 0.18f;
                desiredAltitude = Mathf.Clamp(desiredAltitude * Mathf.Exp(-rate * steps), 0.008f, 0.42f);
                if (desiredAltitude >= 0.26f && steps < 0f)
                {
                    surfaceMode = false;
                    topDown = false;
                    desiredDistance = surfaceExit;
                    SetAtmosphereVisible(true);
                    RestoreOrbitSky();
                }
                return;
            }

            float extra = Mathf.Max(0.004f, desiredDistance - 1f);
            extra *= Mathf.Exp(-0.28f * steps);
            desiredDistance = 1f + Mathf.Clamp(extra, closestDistance - 1f, 9f);
        }

        public void EnterSurface(bool overhead = false)
        {
            if (!target) return;
            surfaceMode = true;
            topDown = overhead;
            Vector3 world = transform.position - target.transform.position;
            focus = target.transform.InverseTransformDirection(world.sqrMagnitude > 0.01f ? world.normalized : Vector3.back);
            if (focus.sqrMagnitude < 0.1f) focus = Vector3.back;
            focus.Normalize();
            heading = yaw;
            lookPitch = overhead ? 89f : 16f;
            surfaceAltitude = desiredAltitude = overhead ? 0.22f : 0.010f;
            distance = desiredDistance = 1.04f;
            SetAtmosphereVisible(false);
        }

        public void SetTopDown(bool overhead)
        {
            if (!surfaceMode) EnterSurface(overhead);
            topDown = overhead;
            lookPitch = overhead ? 89f : 16f;
            desiredAltitude = overhead ? Mathf.Max(desiredAltitude, 0.18f) : Mathf.Min(desiredAltitude, 0.022f);
        }

        public void Walk(float forward, float strafe)
        {
            if (!surfaceMode || !target) return;
            Vector3 up = LocalFocusUp();
            Vector3 ahead = Vector3.ProjectOnPlane(Quaternion.Euler(0f, heading, 0f) * Vector3.forward, up);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.Cross(up, Vector3.right);
            ahead.Normalize();
            Vector3 right = Vector3.Cross(up, ahead).normalized;
            Vector3 move = ahead * forward + right * strafe;
            if (move.sqrMagnitude < 1e-6f) return;
            float speed = topDown ? 0.55f : 0.20f;
            focus = (focus + move.normalized * speed * 0.016f).normalized;
        }

        void LateUpdate()
        {
            if (!target) return;
            ReadInput();
            distance = Mathf.Lerp(distance, desiredDistance, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
            if (!surfaceMode && desiredDistance <= surfaceEnter && Application.IsPlaying(gameObject))
                EnterSurface(false);
            if (surfaceMode) PositionSurface();
            else PositionOrbit();
        }

        void ReadInput()
        {
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            if (keys != null && keys.homeKey.wasPressedThisFrame) { ResetView(); return; }
            if (surfaceMode && keys != null && keys.tKey.wasPressedThisFrame) SetTopDown(!topDown);

            if (mouse != null)
            {
                bool look = mouse.rightButton.isPressed || mouse.middleButton.isPressed
                    || (leftDragOrbits && mouse.leftButton.isPressed);
                if (look)
                {
                    var drag = mouse.delta.ReadValue() * (dragSpeed * 115f / Mathf.Max(Screen.height, 1));
                    if (surfaceMode)
                    {
                        heading = (heading + drag.x) % 360f;
                        lookPitch = Mathf.Clamp(lookPitch + drag.y, topDown ? 70f : -8f, 89f);
                    }
                    else Orbit(-drag.x, -drag.y);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0) Zoom(Mathf.Abs(scroll) >= 100 ? scroll / 120f : Mathf.Sign(scroll));
            }

            if (keys == null) return;
            if (surfaceMode)
            {
                float forward = 0f, strafe = 0f;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) forward += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) forward -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) strafe += 1f;
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) strafe -= 1f;
                if (forward != 0f || strafe != 0f)
                {
                    float step = (topDown ? 0.55f : 0.20f) * Time.unscaledDeltaTime;
                    Vector3 up = LocalFocusUp();
                    Vector3 ahead = Vector3.ProjectOnPlane(Quaternion.Euler(0f, heading, 0f) * Vector3.forward, up);
                    if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.Cross(up, Vector3.right);
                    ahead.Normalize();
                    Vector3 right = Vector3.Cross(up, ahead).normalized;
                    focus = (focus + (ahead * forward + right * strafe).normalized * step).normalized;
                }
            }
            else
            {
                float speed = Mathf.Min(1f, Mathf.Max(0.04f, (distance - 1f) * 1.15f));
                float angle = 70 * Time.unscaledDeltaTime * speed;
                if (keys.leftArrowKey.isPressed) Orbit(-angle, 0);
                if (keys.rightArrowKey.isPressed) Orbit(angle, 0);
                if (keys.upArrowKey.isPressed) Orbit(0, angle);
                if (keys.downArrowKey.isPressed) Orbit(0, -angle);
            }
        }

        void PositionCamera()
        {
            if (!target) return;
            if (surfaceMode) PositionSurface();
            else PositionOrbit();
        }

        void PositionOrbit()
        {
            var orbit = Quaternion.Euler(pitch, yaw, 0);
            var offset = orbit * Vector3.back * (target.Radius * distance);
            var position = target.transform.position + offset;
            float close = Mathf.InverseLerp(1.55f, closestDistance, distance);
            Quaternion rotation = orbit;
            if (close > 0f)
            {
                Vector3 up = offset.normalized;
                Vector3 tangent = Vector3.ProjectOnPlane(orbit * Vector3.forward, up);
                if (tangent.sqrMagnitude < 1e-4f) tangent = Vector3.Cross(up, Vector3.right);
                tangent.Normalize();
                Vector3 horizon = (tangent * 0.94f - up * 0.10f).normalized;
                rotation = Quaternion.Slerp(orbit, Quaternion.LookRotation(horizon, up), close);
            }
            transform.SetPositionAndRotation(position, rotation);
            ApplyLens(close, false);
            SetAtmosphereVisible(distance > 1.14f);
        }

        void PositionSurface()
        {
            surfaceAltitude = Mathf.Lerp(surfaceAltitude, desiredAltitude, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            Vector3 localUp = LocalFocusUp();
            Vector3 up = target.transform.TransformDirection(localUp).normalized;
            float ground = target.SurfaceRadius(localUp);
            Vector3 forward = Vector3.ProjectOnPlane(target.transform.TransformDirection(
                Quaternion.Euler(0f, heading, 0f) * Vector3.forward), up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(target.transform.forward, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.Cross(up, Vector3.right);
            forward.Normalize();

            Vector3 position;
            Quaternion rotation;
            if (topDown)
            {
                position = target.transform.position + up * (ground + surfaceAltitude * target.Radius);
                rotation = Quaternion.LookRotation(-up, forward);
            }
            else
            {
                float lift = surfaceAltitude * target.Radius;
                Vector3 back = -forward;
                position = target.transform.position + up * (ground + lift) + back * (lift * 1.55f);
                float pitchRad = lookPitch * Mathf.Deg2Rad;
                Vector3 look = (forward * Mathf.Cos(pitchRad) - up * Mathf.Sin(pitchRad)).normalized;
                rotation = Quaternion.LookRotation(look, up);
            }
            transform.SetPositionAndRotation(position, rotation);
            ApplyLens(1f, true);
            SetAtmosphereVisible(false);
        }

        Vector3 LocalFocusUp()
        {
            return focus.sqrMagnitude > 0.1f ? focus.normalized : Vector3.back;
        }

        void ApplyLens(float close, bool surface)
        {
            if (!lens) lens = GetComponent<Camera>();
            if (!lens) return;
            lens.nearClipPlane = surface ? 0.002f : Mathf.Lerp(0.05f, 0.006f, close);
            lens.farClipPlane = 1000f;
            lens.fieldOfView = surface ? (topDown ? 52f : 72f) : Mathf.Lerp(48f, 62f, close);
            if (surface) ApplySurfaceSky();
            else RestoreOrbitSky();
        }

        void ApplySurfaceSky()
        {
            if (!lens) return;
            Light sun = RenderSettings.sun;
            if (!sun) sun = FindFirstObjectByType<Light>();
            Vector3 up = target ? (transform.position - target.transform.position).normalized : Vector3.up;
            float mu = sun ? Vector3.Dot(up, -sun.transform.forward) : 0.6f;
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.14f, 0.22f, mu));
            if (day < 0.06f)
            {
                RestoreOrbitSky();
                return;
            }
            lens.clearFlags = CameraClearFlags.SolidColor;
            Color dusk = new Color(0.78f, 0.42f, 0.24f);
            Color noon = new Color(0.40f, 0.64f, 0.93f);
            Color sky = Color.Lerp(dusk, noon, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.50f, mu)));
            lens.backgroundColor = Color.Lerp(new Color(0.012f, 0.018f, 0.04f), sky, day);
        }

        void RestoreOrbitSky()
        {
            if (!lens) lens = GetComponent<Camera>();
            if (!lens) return;
            lens.clearFlags = CameraClearFlags.Skybox;
            lens.backgroundColor = new Color(0.012f, 0.018f, 0.04f);
        }

        void SetAtmosphereVisible(bool visible)
        {
            if (!atmosphereResolved)
            {
                atmosphereResolved = true;
                if (target)
                {
                    var limb = target.transform.Find("Atmospheric Limb");
                    if (limb) atmosphere = limb.GetComponent<Renderer>();
                }
            }
            if (atmosphere) atmosphere.enabled = visible;
        }
    }
}
