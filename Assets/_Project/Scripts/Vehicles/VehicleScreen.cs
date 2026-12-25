using UnityEngine;

namespace ARO.Vehicles
{
    /// <summary>
    /// The tablet in a vehicle's cabin (docs/VEHICLE_KIT.md, "The screen in the cabin"). Whoever has something to show, the live map for one, gives it a picture: a RenderTexture drawn as often as it likes.
    /// Every vehicle's screen has the same shape, <see cref="Aspect"/> wide to high, so one picture fits them all. Reach it through <see cref="VehicleRig.screen"/>.
    /// </summary>
    public class VehicleScreen : MonoBehaviour
    {
        /// <summary>Width by height of the picture area of every cabin screen (16:10, a tablet lying down).</summary>
        public const float Aspect = 1.6f;

        Renderer _surface; Material _mat; Texture _rest; DriverRig _driver;
        static readonly int Map = Shader.PropertyToID("_BaseMap"), Glow = Shader.PropertyToID("_Glow");

        /// <summary>The flat piece the picture lies on (node "display" of the vehicle file).</summary>
        public Renderer Surface => _surface;
        /// <summary>The camera sits inside this vehicle: only then is the screen worth drawing for.</summary>
        public bool InView => _driver != null && _driver.seenFromInside;
        /// <summary>What is on it now.</summary>
        public Texture Showing => _mat != null ? _mat.GetTexture(Map) : null;

        internal void Bind(Renderer surface, Texture rest) { _surface = surface; _mat = surface.sharedMaterial; _rest = rest; Rest(); }

        /// <summary>Puts a picture on the screen. The picture is shown as it is, its top at the top; it stays until the next call. The caller keeps it alive.</summary>
        public void Show(Texture picture) { if (_mat != null) _mat.SetTexture(Map, picture != null ? picture : _rest); }
        /// <summary>Back to the picture the vehicle came with.</summary>
        public void Rest() => Show(null);

        void Start() => _driver = GetComponent<DriverRig>();
        void LateUpdate() { if (_mat != null && InView) _mat.SetFloat(Glow, Mathf.Lerp(0.62f, 1f, Mathf.InverseLerp(0.12f, 0.5f, VehicleSky.Light))); }      // it dims itself in the dark, as a tablet does
        void OnDestroy() { if (_mat != null) Destroy(_mat); }
    }
}
