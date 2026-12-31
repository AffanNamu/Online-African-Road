using System;
using UnityEngine.Events;
namespace UnityEngine.EventSystems
{
    public class BaseEventData { }
    public interface IEventSystemHandler { }
    public class PointerEventData : BaseEventData { public PointerEventData(EventSystem es) { } public bool dragging; public RaycastResult pointerCurrentRaycast, pointerPressRaycast; public Vector2 position, delta; public int pointerId; public GameObject pointerPress, pointerEnter; public float scrollDelta_y; public Vector2 scrollDelta; public int clickCount; public Camera pressEventCamera; public int button_; public InputButton button; public enum InputButton { Left, Right, Middle } }
    public interface IPointerClickHandler : IEventSystemHandler { void OnPointerClick(PointerEventData e); }
    public interface IPointerEnterHandler : IEventSystemHandler { void OnPointerEnter(PointerEventData e); }
    public interface IPointerExitHandler : IEventSystemHandler { void OnPointerExit(PointerEventData e); }
    public interface IPointerDownHandler : IEventSystemHandler { void OnPointerDown(PointerEventData e); }
    public interface IPointerUpHandler : IEventSystemHandler { void OnPointerUp(PointerEventData e); }
    public interface IDragHandler : IEventSystemHandler { void OnDrag(PointerEventData e); }
    public interface IBeginDragHandler : IEventSystemHandler { void OnBeginDrag(PointerEventData e); }
    public interface IEndDragHandler : IEventSystemHandler { void OnEndDrag(PointerEventData e); }
    public interface IScrollHandler : IEventSystemHandler { void OnScroll(PointerEventData e); }
    public struct RaycastResult { public GameObject gameObject; }
    public class EventSystem : MonoBehaviour { public static EventSystem current; public void RaycastAll(PointerEventData d, System.Collections.Generic.List<RaycastResult> r) { } public GameObject currentSelectedGameObject; public void SetSelectedGameObject(GameObject g) { } }
    public static class ExecuteEvents { public static GameObject GetEventHandler<T>(GameObject g) where T : IEventSystemHandler => null; }
    public class StandaloneInputModule : MonoBehaviour { }
    public class BaseInputModule : MonoBehaviour { }
}
namespace UnityEngine.UI
{
    public class Graphic : MonoBehaviour { protected static Texture2D s_WhiteTexture; public Color color; public bool raycastTarget; public Material material; public virtual Texture mainTexture => null; public CanvasRenderer canvasRenderer; public RectTransform rectTransform => (RectTransform)transform; public void SetAllDirty() { } public virtual void SetMaterialDirty() { } public virtual void SetVerticesDirty() { } protected virtual void OnPopulateMesh(VertexHelper vh) { } protected virtual void OnEnable() { } protected virtual void OnDisable() { } protected virtual void OnDestroy() { } public void CrossFadeAlpha(float a, float d, bool i) { } }
    public class VertexHelper { public int currentVertCount; public void Clear() { } public void AddVert(UIVertex v) { } public void AddVert(Vector3 p, Color32 c, Vector4 uv) { } public void AddTriangle(int a, int b, int c) { } }
    public class MaskableGraphic : Graphic { }
    public class Image : MaskableGraphic { public Sprite sprite; public bool preserveAspect; public enum Type { Simple, Sliced, Tiled, Filled } public Type type; public enum FillMethod { Horizontal } public FillMethod fillMethod; public float fillAmount; public bool fillCenter; public float pixelsPerUnitMultiplier; }
    public class RawImage : MaskableGraphic { public Texture texture; public Rect uvRect; }
    public class Text : MaskableGraphic
    {
        public string text; public Font font; public int fontSize; public FontStyle fontStyle; public TextAnchor alignment; public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow;
        public float lineSpacing; public bool resizeTextForBestFit; public int resizeTextMinSize, resizeTextMaxSize; public float preferredWidth, preferredHeight; public bool supportRichText;
    }
    public class Selectable : MonoBehaviour { public Graphic targetGraphic; public enum Transition { None, ColorTint } public Transition transition; public bool interactable; public ColorBlock colors; public Navigation navigation; }
    public struct ColorBlock { public Color normalColor, highlightedColor, pressedColor, selectedColor, disabledColor; public float colorMultiplier, fadeDuration; public static ColorBlock defaultColorBlock; }
    public struct Navigation { public enum Mode { None } public Mode mode; }
    public class Button : Selectable { public UnityEvent onClick = new UnityEvent(); }
    public class InputField : Selectable
    {
        public string text; public Text textComponent; public Graphic placeholder; public int characterLimit; public enum ContentType { Standard, Password, EmailAddress } public ContentType contentType; public UnityEvent<string> onValueChanged; public UnityEvent<string> onEndEdit;
        public enum LineType { SingleLine, MultiLineSubmit, MultiLineNewline } public LineType lineType; public void ForceLabelUpdate() { } public bool isFocused; public void ActivateInputField() { } public void DeactivateInputField() { } public int caretPosition; public Color caretColor, selectionColor; public bool customCaretColor;
    }
    public class ScrollRect : MonoBehaviour { public RectTransform content, viewport; public bool horizontal, vertical; public float scrollSensitivity; public Vector2 normalizedPosition; public enum MovementType { Clamped } public MovementType movementType; }
    public class LayoutElement : MonoBehaviour { public float preferredHeight, preferredWidth, minHeight, minWidth, flexibleHeight, flexibleWidth; }
    public class HorizontalOrVerticalLayoutGroup : MonoBehaviour { public float spacing; public RectOffset padding; public bool childControlWidth, childControlHeight, childForceExpandWidth, childForceExpandHeight; public TextAnchor childAlignment; }
    public class VerticalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class HorizontalLayoutGroup : HorizontalOrVerticalLayoutGroup { }
    public class ContentSizeFitter : MonoBehaviour { public enum FitMode { Unconstrained, PreferredSize } public FitMode verticalFit, horizontalFit; }
    public class CanvasScaler : MonoBehaviour { public float dynamicPixelsPerUnit; public enum ScaleMode { ScaleWithScreenSize } public ScaleMode uiScaleMode; public Vector2 referenceResolution; public float matchWidthOrHeight; }
    public class GraphicRaycaster : MonoBehaviour { }
    public class RectMask2D : MonoBehaviour { }
    public class Mask : MonoBehaviour { public bool showMaskGraphic; }
    public class Outline : MonoBehaviour { public Color effectColor; public Vector2 effectDistance; }
    public class Shadow : MonoBehaviour { public Color effectColor; public Vector2 effectDistance; }
}
namespace UnityEngine.InputSystem
{
    public class InputDevice { }
    public class AxisControl { public float ReadValue() => 0f; }
    public class ButtonControl : AxisControl { public bool wasPressedThisFrame, wasReleasedThisFrame, isPressed; }
    public class Keyboard : InputDevice
    {
        public static Keyboard current; public ButtonControl this[Key k] => null;
        public ButtonControl escapeKey, spaceKey, enterKey, numpadEnterKey, tabKey, upArrowKey, downArrowKey, leftArrowKey, rightArrowKey, aKey, bKey, cKey, dKey, eKey, fKey, gKey, hKey, iKey, jKey, kKey, lKey, mKey, nKey, oKey, pKey, qKey, rKey, sKey, tKey, uKey, vKey, wKey, xKey, yKey, zKey, f1Key, f2Key, f3Key, f4Key, f5Key, f6Key, f7Key, f8Key, f9Key, f10Key, f11Key, f12Key;
    }
    public enum Key { A, W, S, D }
    public class Vector2Control { public AxisControl x, y; public Vector2 ReadValue() => default; }
    public class Vector3Control { public AxisControl x, y, z; public Vector3 ReadValue() => default; }
    public class Mouse : InputDevice { public static Mouse current; public ButtonControl leftButton, rightButton, middleButton; public Vector2Control position, delta, scroll; }
    public class Touchscreen : InputDevice { public static Touchscreen current; public Controls.TouchControl primaryTouch; public Utilities.ReadOnlyArray<Controls.TouchControl> touches; }
    public class Gamepad : InputDevice { public static Gamepad current; public ButtonControl leftTrigger, rightTrigger; public Vector2Control leftStick, rightStick; }
    public class Accelerometer : InputDevice { public static Accelerometer current; public Vector3Control acceleration; }
    public static class InputSystem { public static void EnableDevice(InputDevice d) { } public static void DisableDevice(InputDevice d) { } }
}
namespace UnityEngine.InputSystem.Controls { public class TouchControl { public ButtonControl press; public Vector2Control position; } }
namespace UnityEngine.InputSystem.Utilities
{
    public struct ReadOnlyArray<T> : System.Collections.Generic.IEnumerable<T>
    {
        public int Count => 0; public T this[int i] => default; public System.Collections.Generic.IEnumerator<T> GetEnumerator() => null; System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null;
    }
}
namespace UnityEngine.InputSystem.EnhancedTouch
{
    public static class EnhancedTouchSupport { public static void Enable() { } public static void Disable() { } }
    public struct Touch { public static Utilities.ReadOnlyArray<Touch> activeTouches => default; public bool valid => false; public int touchId => 0; public bool ended => false; public bool began => false; public Vector2 screenPosition => default; }
}
namespace UnityEngine
{
    // Unity 6 names of what the 2021 module package still calls PhysicMaterial
    public class PhysicsMaterial : PhysicMaterial { public PhysicsMaterial() { } public PhysicsMaterial(string n) : base(n) { } public new PhysicsMaterialCombine frictionCombine, bounceCombine; }
    public enum PhysicsMaterialCombine { Average, Multiply, Minimum, Maximum }
}
namespace Unity.Collections
{
    public struct FixedString32Bytes : System.IEquatable<FixedString32Bytes> { public FixedString32Bytes(string s) { } public bool Equals(FixedString32Bytes o) => true; }
    public struct FixedString64Bytes : System.IEquatable<FixedString64Bytes> { public FixedString64Bytes(string s) { } public bool Equals(FixedString64Bytes o) => true; }
}
namespace Unity.Netcode
{
    // the part of Netcode for GameObjects that the game uses
    public interface IReaderWriter { }
    public struct BufferSerializer<T> where T : IReaderWriter { public void SerializeValue<V>(ref V v) where V : unmanaged { } }
    public interface INetworkSerializable { void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter; }
    public struct NetworkTime { public double Time => 0; }
    public class NetworkManager : UnityEngine.MonoBehaviour { public static NetworkManager Singleton => null; public const ulong ServerClientId = 0; public System.Collections.Generic.IReadOnlyList<ulong> ConnectedClientsIds => null; public NetworkTime ServerTime => default; public NetworkTime LocalTime => default; public bool IsServer, IsHost, IsListening, IsConnectedClient, ShutdownInProgress; public ulong LocalClientId; public void Shutdown(bool discard = false) { } }
    public class NetworkObject : UnityEngine.MonoBehaviour { }
    public class NetworkBehaviour : UnityEngine.MonoBehaviour { public bool IsOwner, IsServer, IsHost, IsClient, IsSpawned; public RpcTarget RpcTarget => null; public ulong OwnerClientId; public virtual void OnNetworkSpawn() { } public virtual void OnNetworkDespawn() { } public virtual void OnDestroy() { } }
    public enum NetworkVariableReadPermission { Everyone, Owner } public enum NetworkVariableWritePermission { Server, Owner }
    public class NetworkVariable<T>
    {
        public NetworkVariable(T v = default, NetworkVariableReadPermission r = default, NetworkVariableWritePermission w = default) { }
        public T Value; public delegate void Changed(T was, T now); public event Changed OnValueChanged;
    }
    public enum SendTo { Owner, Server, Everyone, NotOwner, SpecifiedInParams } public class RpcAttribute : System.Attribute { public bool RequireOwnership; public RpcAttribute(SendTo t) { } }
    public enum RpcTargetUse { Temp, Persistent } public class BaseRpcTarget { } public struct RpcParams { public static implicit operator RpcParams(BaseRpcTarget t) => default; } public class RpcTarget { public BaseRpcTarget Single(ulong client, RpcTargetUse use) => null; }
}
namespace ARO.Multiplayer
{
    // stand-ins for the files that need Unity Gaming Services (not available outside the Unity install)
    public class SessionService
    {
        public const int MaxPlayers = 8; public ARO.NetCore.SessionState State; public string Message, Code; public bool IsHost, IsStreet, NetworkAlive;
        public event System.Action<ARO.NetCore.SessionState, string> StateChanged;
        public System.Threading.Tasks.Task<string> CreateAsync(string n) => null; public System.Threading.Tasks.Task<bool> JoinByCodeAsync(string c) => null; public System.Threading.Tasks.Task<bool> JoinStreetAsync(string s) => null; public System.Threading.Tasks.Task LeaveAsync() => null; public void Trace() { } public System.Threading.Tasks.Task<System.Collections.Generic.List<(string name, int players)>> StreetsAsync() => null;
    }
}
namespace ARO.World
{
    public sealed class RenderingRig : UnityEngine.MonoBehaviour
    {
        public static float Scale; public static ARO.NetCore.QualityTier Current; public ARO.NetCore.QualityTier Tier; public TimeOfDay timeOfDay; public WeatherSystem weather;
        public void Init(UnityEngine.Camera c, UnityEngine.Light l) { } public void SeeTo(float m) { }
    }
}
