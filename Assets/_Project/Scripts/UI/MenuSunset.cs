using UnityEngine;
using UnityEngine.Rendering;

namespace Rubber.UI
{
    [RequireComponent(typeof(Camera))]
    public sealed class MenuSunset : MonoBehaviour
    {
        [SerializeField] Texture2D villa;
        [SerializeField] Shader poolShader;
        [SerializeField] GameObject models;
        [SerializeField] Light sunlight;

        // Fixed projection used for the GameplayScene background render.
        const float Aspect = 2932f / 1632f;
        const float Water = 1.48f;
        Camera view;
        Transform palm, duck;
        Quaternion palmRest;
        Material surface;
        Mesh mesh;
        float clock;

        void Awake()
        {
            view = GetComponent<Camera>();
            transform.SetPositionAndRotation(new Vector3(-20.55f, 3.15f, -5.7f), Quaternion.Euler(-10.5f, 33.5f, 0));
            view.cullingMask = 1;
            view.useOcclusionCulling = false;
            sunlight.transform.rotation = Quaternion.Euler(8.4f, 93.25f, 0);
            sunlight.color = new Color(1, .549f, .356f);
            sunlight.intensity = 1.64f;
            sunlight.shadows = LightShadows.None;
            sunlight.enabled = true;

            var stage = Instantiate(models).transform;
            palm = stage.Find("Palm");
            duck = stage.Find("Duck");
            palmRest = palm.rotation;
            duck.rotation = Quaternion.Euler(0, 245, 0) * duck.rotation;
            duck.localScale *= 2.35f;
            surface = new Material(poolShader) { mainTexture = villa };
            mesh = BuildPool();
            stage.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = stage.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            UpdatePose();
        }

        Mesh BuildPool()
        {
            // Back plane and the L-shaped water opening share the same camera projection.
            view.fieldOfView = 70;
            var nearEdge = new Vector2[] {
                new(34,320), new(102,289), new(276,282), new(469,310),
                new(162,356), new(166,311)
            };
            var vertices = new Vector3[10];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 uv = i < 4 ? new Vector2(i % 2, i / 2) :
                    new Vector2(nearEdge[i-4].x / 733, 1 - nearEdge[i-4].y / 408);
                Vector3 ray = transform.rotation * new Vector3((2*uv.x-1)*Aspect, 2*uv.y-1, 1/Mathf.Tan(35*Mathf.Deg2Rad));
                vertices[i] = transform.position + ray * (i < 4 ? 45 : (Water-transform.position.y)/ray.y);
            }
            return new Mesh {
                name = "Villa and pool surface", vertices = vertices,
                triangles = new[] {0,2,1, 1,2,3, 4,5,9, 5,6,9, 6,7,9, 7,8,9}
            };
        }

        void Update()
        {
            clock += Mathf.Min(Time.unscaledDeltaTime, .08f);
            UpdatePose();
        }

        void UpdatePose()
        {
            // Crop the render and 3D foreground together on non-16:9 displays.
            float fit = Mathf.Min(1, Aspect / view.aspect);
            view.fieldOfView = 2 * Mathf.Atan(fit * Mathf.Tan(35*Mathf.Deg2Rad)) * Mathf.Rad2Deg;
            surface.SetVector("_Fit", new Vector4(fit * view.aspect / Aspect, fit, 0, 0));
            float t = clock;
            float breeze = .66f*Mathf.Sin(.86f*t) + .25f*Mathf.Sin(1.53f*t+.6f);
            palm.rotation = Quaternion.Euler(.29f*Mathf.Sin(.73f*t), 0, breeze) * palmRest;
            const float x = -19.35f, z = 7.5f;
            float a = 2.1f*x + 3.4f*z - 2.3f*t;
            float b = -4.2f*x + 1.8f*z - 2.8f*t;
            float heave = .019f*Mathf.Sin(a) + .012f*Mathf.Sin(b);
            duck.position = new Vector3(x, Water - .155f + heave, z);
            surface.SetVector("_Duck", new Vector4(x,z,t,0));
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(surface);
        }
    }
}
