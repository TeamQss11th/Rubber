using UnityEngine;

namespace Rubber.World
{
    // The shower linen has two faces with matching rows of pleats.
    public sealed class GatheredLinen : MonoBehaviour
    {
        public Transform[] rings;
        public float travel;
        public bool startDrawn;
        const float Gathered = .47f;
        Mesh cloth;
        Vector3[] rest, work;
        BoxCollider box;
        IslandFixture fixture;
        int columns;
        float lag, lagSpeed, amount;

        public void Initialize(MeshFilter filter, BoxCollider collider)
        {
            box = collider;
            fixture = GetComponent<IslandFixture>();
            // The edit-mode preview uses a compressed rest mesh. Animate in rail space.
            filter.transform.localPosition = Vector3.zero;
            filter.transform.localRotation = Quaternion.identity;
            filter.transform.localScale = Vector3.one;
            cloth = filter.mesh;
            cloth.MarkDynamic();
            rest = cloth.vertices;
            work = new Vector3[rest.Length];
            columns = 1;
            while (columns < rest.Length && rest[columns].x > rest[columns-1].x) columns++;
            Draw(fixture.Progress,0);
            enabled = false;
        }

        float Width(float t) => Mathf.Lerp(Gathered,travel,t);

        public void GetVolume(float t, Vector3 origin, Quaternion rotation, out Vector3 center, out Vector3 half)
        {
            half = new Vector3(Width(t)*.5f,1.04f,.064f);
            center = origin + rotation*new Vector3(half.x,-1.08f,0);
        }

        public void Draw(float t, float speed)
        {
            amount = t;
            float width = Width(t);
            box.center = new Vector3(width*.5f,-1.08f,0);
            box.size = new Vector3(width,2.08f,.128f);
            for (int i=0;i<rings.Length;i++)
            {
                float u = i/(float)(rings.Length-1);
                rings[i].position = transform.TransformPoint(Mathf.Lerp(.014f,width-.014f,u),0,0);
            }
            lag = Mathf.SmoothDamp(lag, -.073f*speed, ref lagSpeed, .105f, Mathf.Infinity, Time.fixedDeltaTime);
            enabled = true;
            Deform();
        }

        void FixedUpdate()
        {
            if (fixture.enabled) return;
            lag = Mathf.SmoothDamp(lag,0,ref lagSpeed,.13f);
            if (Mathf.Abs(lag)<.0005f) { lag = lagSpeed = 0; enabled = false; }
            Deform();
        }

        void Deform()
        {
            float width = Width(amount);
            for(int i=0;i<rest.Length;i++)
            {
                var p = rest[i];
                float u = (i%columns)/(float)(columns-1);
                float hem = Mathf.Clamp01(-p.y/2.12f);
                float pull = hem*hem*lag*u;
                // Keep the folds deep at the stack; straighten and tension them as the rings separate.
                float flare = (p.x - rest[i%columns].x)*Mathf.Lerp(.88f,.24f,amount);
                p.x = width*u + flare + pull;
                p.z = p.z*Mathf.Lerp(1.42f,.49f,amount) + pull*.32f;
                p.y += .025f*Mathf.Abs(pull);
                work[i]=p;
            }
            cloth.vertices=work;
            cloth.RecalculateBounds();
            cloth.RecalculateNormals();
        }

        void OnDestroy()
        {
            if (cloth) Destroy(cloth);
        }
    }
}
