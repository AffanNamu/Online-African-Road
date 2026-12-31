using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// A list that follows the finger (the lists of the menu listened to the mouse wheel only, so on a phone everything below the first rows was out of reach).
    /// It sits on the list's window; a drag that begins on a row or a button of the list comes up to it, and that button is then not pressed. After a quick swipe the list runs on and slows down.
    /// </summary>
    public sealed class FingerScroll : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float Slow = 4.5f, Stop = 25f;        // per second; stage units per second
        Action<float> _by; Canvas _canvas; float _speed, _moved; bool _down;

        public static void On(RectTransform view, Action<float> by)
        {
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(1, 1, 1, 0.001f);      // the gaps between the rows can be dragged as well
            var f = view.gameObject.AddComponent<FingerScroll>(); f._by = by; f._canvas = view.GetComponentInParent<Canvas>();
        }

        public void OnBeginDrag(PointerEventData e) { _down = true; _speed = _moved = 0f; }
        public void OnDrag(PointerEventData e)
        {
            float k = _canvas != null ? _canvas.transform.lossyScale.y : 1f, d = e.delta.y / Mathf.Max(0.01f, k); _by?.Invoke(d); _moved += Mathf.Abs(d);
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.005f); _speed = Mathf.Lerp(_speed, d / dt, 0.45f);
        }
        public void OnEndDrag(PointerEventData e) { _down = false; if (SmokeMode.E2E) Debug.Log($"[Fingers] moved {_moved:F0}"); }

        void Update()
        {
            if (_down || _speed == 0f) return;
            float dt = Time.unscaledDeltaTime; _by?.Invoke(_speed * dt); _speed *= Mathf.Exp(-Slow * dt); if (Mathf.Abs(_speed) < Stop) _speed = 0f;
        }
    }
}
