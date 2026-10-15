using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;

namespace ITKamianets.Engine.Input
{
    /// <summary>
    /// A screen area where dragging a finger turns the view: put it on a UI element with a
    /// raycast target (an invisible Image covering, say, the right half of the screen). Each
    /// frame's drag goes to the Look control of <see cref="EngineTouchControls"/> in pixels;
    /// <see cref="EngineInput.ReadLookDegrees"/> turns it into degrees like a mouse. Buttons
    /// drawn above the area take their own touches, and only the first finger on the area looks.
    /// </summary>
    [AddComponentMenu("IT Kamianets/Touch Look Area")]
    public class TouchLookArea : OnScreenControl, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        private const int NoPointer = int.MinValue;

        [InputControl(layout = "Vector2")]
        [SerializeField] private string controlPath = EngineTouchControls.Path(EngineTouchControls.Look);

        private int _pointer = NoPointer;
        private Vector2 _drag;
        private bool _moving;

        protected override string controlPathInternal
        {
            get => controlPath;
            set => controlPath = value;
        }

        protected override void OnDisable()
        {
            _pointer = NoPointer;
            _drag = Vector2.zero;
            _moving = false;
            base.OnDisable();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointer == NoPointer)
            {
                _pointer = eventData.pointerId;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointer)
            {
                _pointer = NoPointer;
            }
        }

        // Look follows the finger from the first pixel, without the drag threshold.
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            eventData.useDragThreshold = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId == _pointer)
            {
                _drag += eventData.delta;
            }
        }

        // One value per frame: this frame's drag, then a zero once the finger stops.
        private void Update()
        {
            if (_drag != Vector2.zero)
            {
                SendValueToControl(_drag);
                _drag = Vector2.zero;
                _moving = true;
            }
            else if (_moving)
            {
                SendValueToControl(Vector2.zero);
                _moving = false;
            }
        }
    }
}
