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
        [SerializeField, Min(1.01f)] float closestDistance = 1.028f;
        float yaw, pitch, distance, desiredDistance;
        Camera lens;

        public bool LeftDragOrbits
        {
            get => leftDragOrbits;
            set => leftDragOrbits = value;
        }

        public float Distance => distance;

        void Awake() => lens = GetComponent<Camera>();

        void OnEnable() => ResetView();

        public void ResetView()
        {
            yaw = pitch = 0;
            distance = desiredDistance = initialDistance;
            PositionCamera();
        }

        public void Orbit(float horizontal, float vertical)
        {
            yaw = (yaw + horizontal) % 360;
            pitch = Mathf.Clamp(pitch + vertical, -89f, 89f);
        }

        public void Zoom(float steps)
        {
            float extra = Mathf.Max(0.01f, desiredDistance - 1f);
            extra *= Mathf.Exp(-0.22f * steps);
            desiredDistance = 1f + Mathf.Clamp(extra, closestDistance - 1f, 9f);
        }

        void LateUpdate()
        {
            if (!target) return;
            var mouse = Mouse.current;
            float speed = Mathf.Min(1f, Mathf.Max(0.04f, (distance - 1f) * 1.15f));
            if (mouse != null)
            {
                bool orbitDrag = mouse.rightButton.isPressed || mouse.middleButton.isPressed
                    || (leftDragOrbits && mouse.leftButton.isPressed);
                if (orbitDrag)
                {
                    var drag = mouse.delta.ReadValue() * (dragSpeed * speed * 115f / Mathf.Max(Screen.height, 1));
                    Orbit(-drag.x, -drag.y);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0) Zoom(Mathf.Abs(scroll) >= 100 ? scroll / 120f : Mathf.Sign(scroll));
            }

            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.homeKey.wasPressedThisFrame) { ResetView(); return; }
                float angle = 70 * Time.unscaledDeltaTime * speed;
                if (keys.leftArrowKey.isPressed) Orbit(-angle, 0);
                if (keys.rightArrowKey.isPressed) Orbit(angle, 0);
                if (keys.upArrowKey.isPressed) Orbit(0, angle);
                if (keys.downArrowKey.isPressed) Orbit(0, -angle);
            }
            distance = Mathf.Lerp(distance, desiredDistance, 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime));
            PositionCamera();
        }

        void PositionCamera()
        {
            if (!target) return;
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
            if (!lens) lens = GetComponent<Camera>();
            if (lens)
            {
                lens.nearClipPlane = Mathf.Lerp(0.05f, 0.004f, close);
                lens.fieldOfView = Mathf.Lerp(48f, 62f, close);
            }
        }
    }
}
