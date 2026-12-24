using UnityEngine;
using UnityEngine.InputSystem;

namespace GodGame.View
{
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] PlanetView target;
        [SerializeField, Min(0.1f)] float dragSpeed = 1;
        [SerializeField, Range(1.23f, 10)] float initialDistance = 2.85f;
        [SerializeField] bool leftDragOrbits = true;
        float yaw, pitch, distance, desiredDistance;

        public bool LeftDragOrbits
        {
            get => leftDragOrbits;
            set => leftDragOrbits = value;
        }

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
            desiredDistance = 1 + Mathf.Clamp((desiredDistance-1)*Mathf.Exp(-0.17f*steps), 0.23f, 9f);
        }

        void LateUpdate()
        {
            if (!target) return;
            var mouse = Mouse.current;
            float speed = Mathf.Min(1, (distance-1)*0.8f);
            if (mouse != null)
            {
                bool orbitDrag = mouse.rightButton.isPressed || mouse.middleButton.isPressed
                    || (leftDragOrbits && mouse.leftButton.isPressed);
                if (orbitDrag)
                {
                    var drag = mouse.delta.ReadValue() * (dragSpeed*speed*115f/Mathf.Max(Screen.height,1));
                    Orbit(-drag.x, -drag.y);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0) Zoom(Mathf.Abs(scroll) >= 100 ? scroll/120f : Mathf.Sign(scroll));
            }

            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.homeKey.wasPressedThisFrame) { ResetView(); return; }
                float angle = 70 * Time.unscaledDeltaTime * speed;
                if (keys.leftArrowKey.isPressed) Orbit(-angle,0);
                if (keys.rightArrowKey.isPressed) Orbit(angle,0);
                if (keys.upArrowKey.isPressed) Orbit(0,angle);
                if (keys.downArrowKey.isPressed) Orbit(0,-angle);
            }
            distance = Mathf.Lerp(distance, desiredDistance, 1-Mathf.Exp(-14*Time.unscaledDeltaTime));
            PositionCamera();
        }

        void PositionCamera()
        {
            if (!target) return;
            var rotation = Quaternion.Euler(pitch,yaw,0);
            var offset = rotation * Vector3.back * (target.Radius*distance);
            transform.SetPositionAndRotation(target.transform.position + offset, rotation);
        }
    }
}
