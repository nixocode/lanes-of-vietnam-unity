using UnityEngine;
using UnityEngine.UIElements;

namespace LanesOfVietnam.View.UI
{
    /// <summary>
    /// A man walked on a phone (the owner, 2026-12-11: "design the most useful layout thinking mac and mobile"). Until now a
    /// phone could take a man and do nothing with him: no keys to walk him, and a tap on the field was the trigger. Here, as a
    /// shooter on a phone is held: a stick under the left thumb (pushed to its rim, he runs); under the right, FIRE, and AIM
    /// (his sights, the F key's), RELOAD, NADE, KNEE, FLAT, ON ME, LANE (a man in the next lane), STONE (thrown to be heard); at the top, BACK (give him back, Tab). A finger anywhere
    /// else on the field looks about (CameraRig, the jslib's one-finger drag). The thumbs on the pad are kept from the
    /// camera's gestures by LovInput_Pad. Shown only on a touch screen, and only while a man is walked.
    /// </summary>
    public sealed class SoldierPad : VisualElement
    {
        private const float StickSize = 150f, KnobSize = 64f;
        /// <summary>The buttons: how much of the screen they stand clear of its bottom, and how high they reach from there, panel pixels (the words over them: OverlayType).</summary>
        public const float ButtonsUp = 0.06f, ButtonsHigh = 252f;
        private readonly VisualElement _stick, _knob, _buttons, _back;
        private int _stickId = -1, _fireId = -1;
        private Vector2 _stickCentre;
        private bool _shown;

        public SoldierPad(System.Action giveBack)
        {
            name = "soldier-pad";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;
            style.display = DisplayStyle.None;
            // (Kept in sight down the sights and in a scope, where the rest of the HUD is hidden: his trigger is here.)
            style.visibility = Visibility.Visible;

            _stick = new VisualElement { name = "pad-stick" };
            Abs(_stick, StickSize, StickSize);
            _stick.style.left = Length.Percent(4); _stick.style.bottom = Length.Percent(8);
            Round(_stick, StickSize, new Color(0f, 0f, 0f, 0.28f), new Color(1f, 0.92f, 0.7f, 0.45f));
            _knob = new VisualElement { name = "pad-knob", pickingMode = PickingMode.Ignore };
            Abs(_knob, KnobSize, KnobSize);
            Round(_knob, KnobSize, new Color(0.77f, 0.63f, 0.33f, 0.75f), new Color(0.91f, 0.78f, 0.44f, 0.9f));
            _stick.Add(_knob);
            CentreKnob();
            _stick.RegisterCallback<PointerDownEvent>(e => { _stickId = e.pointerId; _stick.CapturePointer(e.pointerId); MoveStick(e.position); e.StopPropagation(); });
            _stick.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == _stickId) MoveStick(e.position); });
            _stick.RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == _stickId) ReleaseStick(); });
            _stick.RegisterCallback<PointerCaptureOutEvent>(_ => ReleaseStick());
            Add(_stick);

            // The right thumb's: FIRE the biggest, nearest the corner; the others around it.
            _buttons = new VisualElement { name = "pad-buttons", pickingMode = PickingMode.Ignore };
            _buttons.style.position = Position.Absolute;
            _buttons.style.right = Length.Percent(3); _buttons.style.bottom = Length.Percent(ButtonsUp * 100f);
            _buttons.style.width = 250; _buttons.style.height = ButtonsHigh;
            Add(_buttons);
            var fire = Button("pad-fire", "FIRE", 104, 4, 4);
            fire.RegisterCallback<PointerDownEvent>(e => { _fireId = e.pointerId; fire.CapturePointer(e.pointerId); Controls.FireByTouch = true; e.StopPropagation(); });
            fire.RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == _fireId) StopFire(); });
            fire.RegisterCallback<PointerCaptureOutEvent>(_ => StopFire());
            Tap(Button("pad-aim", "AIM", 70, 20, 120), Controls.Act.Sights);
            Tap(Button("pad-reload", "RELOAD", 62, 120, 10), Controls.Act.Reload);
            Tap(Button("pad-nade", "NADE", 62, 188, 30), Controls.Act.Grenade);
            Tap(Button("pad-knee", "KNEE", 56, 124, 84), Controls.Act.Crouch);
            Tap(Button("pad-flat", "FLAT", 56, 188, 104), Controls.Act.Prone);
            Tap(Button("pad-onme", "ON ME", 56, 110, 158), Controls.Act.OnMe);
            Tap(Button("pad-lane", "LANE", 56, 176, 172), Controls.Act.NextLane);
            Tap(Button("pad-stone", "STONE", 56, 40, 196), Controls.Act.Stone);

            // (Where: Hud.uss, #pad-back, clear of the squads' cards.)
            _back = new Button(giveBack) { name = "pad-back", text = "BACK", focusable = false };
            _back.AddToClassList("hud-button");
            _back.style.position = Position.Absolute;
            Add(_back);
        }

        /// <summary>Each frame: shown while a man is walked on a touch screen; the jslib told where the pad's thumbs land.</summary>
        public void Refresh(bool walkedByFinger)
        {
            if (walkedByFinger != _shown)
            {
                _shown = walkedByFinger;
                style.display = walkedByFinger ? DisplayStyle.Flex : DisplayStyle.None;
                if (!walkedByFinger) { ReleaseStick(); StopFire(); Controls.HeldByTouch.Clear(); }
            }
            var root = panel?.visualTree;
            if (root == null) return;
            float w = Mathf.Max(1f, root.layout.width), h = Mathf.Max(1f, root.layout.height);
            Rect Frac(Rect r) => Rect.MinMaxRect(r.xMin / w, r.yMin / h, r.xMax / w, r.yMax / h);
            // (Not BACK: one box round it, at the top left, and the buttons, at the bottom right, was two thirds of the screen, and a
            // finger there did not turn him, PLAN §12.208. It is tapped as the bar's buttons are.)
            StickZone = Frac(_stick.worldBound); ButtonsZone = Frac(_buttons.worldBound);
            CameraRig.PadZones(_shown, StickZone, ButtonsZone);
        }

        /// <summary>Where a finger is the pad's and not the camera's, the stick's ground and the buttons', in parts of the screen from its top left.</summary>
        public Rect StickZone { get; private set; }
        public Rect ButtonsZone { get; private set; }

        private VisualElement Button(string id, string text, float size, float right, float bottom)
        {
            var b = new Label(text) { name = id };
            Abs(b, size, size);
            b.style.right = right; b.style.bottom = bottom;
            Round(b, size, new Color(0f, 0f, 0f, 0.4f), new Color(1f, 0.92f, 0.7f, 0.55f));
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.color = new Color(1f, 0.94f, 0.8f);
            b.style.fontSize = size > 90 ? 20 : 13;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            _buttons.Add(b);
            return b;
        }

        private static void Tap(VisualElement b, Controls.Act a)
            => b.RegisterCallback<PointerDownEvent>(e => { Controls.Tap(a); e.StopPropagation(); });

        private void MoveStick(Vector2 at)
        {
            var c = _stick.worldBound.center;
            var d = (at - c) / (StickSize * 0.5f);
            if (d.magnitude > 1f) d.Normalize();
            Controls.Stick = new Vector2(d.x, -d.y);
            _knob.style.left = (StickSize - KnobSize) * 0.5f + d.x * StickSize * 0.5f;
            _knob.style.top = (StickSize - KnobSize) * 0.5f + d.y * StickSize * 0.5f;
        }

        private void ReleaseStick()
        {
            if (_stickId >= 0 && _stick.HasPointerCapture(_stickId)) _stick.ReleasePointer(_stickId);
            _stickId = -1;
            Controls.Stick = Vector2.zero;
            CentreKnob();
        }

        private void StopFire() { _fireId = -1; Controls.FireByTouch = false; }

        private void CentreKnob() { _knob.style.left = _knob.style.top = (StickSize - KnobSize) * 0.5f; }

        private static void Abs(VisualElement e, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.width = w; e.style.height = h;
        }

        private static void Round(VisualElement e, float size, Color fill, Color edge)
        {
            e.style.backgroundColor = fill;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size * 0.5f;
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 2;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = edge;
        }
    }
}
