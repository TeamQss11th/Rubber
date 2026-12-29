using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GrassMeadow : MonoBehaviour
{
    public Transform duck, view;
    public MeshCollider islandSurface;
    [Tooltip("Use the game's player and camera without taking control of input.")]
    public bool gameplay;
    public Transform floorTiles;
    [Tooltip("모래 경계에서 잔디가 원래 크기와 밀도로 자라기까지의 거리(m)")]
    [Range(1,20)] public float beachFade = 6;
    [Tooltip("나비 공터와 초원의 야생화 밀도. 0이면 꽃을 그리지 않습니다.")]
    [Range(0,2)] public float wildflowerDensity = 1;
    WildflowerMeadow flowers;
    System.Collections.Generic.IReadOnlyList<Vector3> clearings;
    internal System.Collections.Generic.IReadOnlyList<Vector3> ButterflyClearings =>
        clearings ??= Rubber.World.IslandWildlife.FindClearings(islandSurface);
    IslandLawn lawn;
    public int LawnBlocks => lawn?.Blocks ?? 0;
    readonly Plane[] planes = new Plane[6];
    float builtFade;
    public Behaviour walkthroughInput;
    public Camera walkthroughCamera;
    public bool automatic = true, wide;
    public bool freeCamera = true, showLod;
    [Range(.5f, 15)] public float cameraSpeed = 4;
    [Range(.02f, .5f)] public float lookSensitivity = .15f;
    [Range(.4f, 2)] public float radius = .95f;
    [Header("Wind")]
    [Tooltip("전체 바람 세기. 0이면 오리에 의한 움직임만 남습니다.")]
    [Range(0, 2)] public float wind = 1;
    [Tooltip("바람이 향하는 방향. 0도는 +X, 90도는 +Z입니다.")]
    [Range(0, 360)] public float direction = 19.36f;
    [Tooltip("초당 바람이 이동하는 거리. 0이면 현재 바람 모양이 멈춥니다.")]
    [Range(0, 8)] public float speed = 1.75f;
    [Tooltip("함께 흔들리는 풀밭 영역의 크기 배율입니다.")]
    [Range(.2f, 5)] public float waveSize = 1;
    [Tooltip("일정한 바람에 더해지는 돌풍 세기입니다.")]
    [Range(0, 2)] public float gustStrength = 1;
    [Tooltip("풀잎 끝이 좌우로 떨리는 정도입니다.")]
    [Range(0, 3)] public float flutter = 1;

    [Header("Camera LOD (Play Mode)")]
    [Min(0)] public float nearDistance = 6;
    [Min(0)] public float farDistance = 12;
    [Tooltip("섬에서 가장 먼 풀잎이 완전히 사라지는 거리(m)")]
    [Min(20)] public float drawDistance = 80;
    readonly Vector4[] fadeRanges = new Vector4[3];
    const int Grid = 10;
    class Tile
    {
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Mesh[] levels;
        public Vector3 center;
        public int current = -1;
    }
    Tile[] tiles;
    Mesh blades;
    MeshRenderer field;
    MaterialPropertyBlock props;
    Renderer ground;
    MaterialPropertyBlock groundProps, originalGroundProps;
    static readonly int[] Palette = {
        Shader.PropertyToID("_Root"), Shader.PropertyToID("_Tip"),
        Shader.PropertyToID("_DeepTip"), Shader.PropertyToID("_DryTip")
    };
    readonly Vector4[] path = new Vector4[9];
    float clock, sample, phase;
    Vector2 windOffset;
    float flutterPhase;
    bool calm;

    void OnEnable()
    {
        field = GetComponent<MeshRenderer>();
        props = new MaterialPropertyBlock();
        if (islandSurface && floorTiles)
        {
            lawn=new IslandLawn(islandSurface,floorTiles,gameplay);
            var terrain=islandSurface.GetComponent<Renderer>();
            if (gameplay && terrain.sharedMaterial.IsKeywordEnabled("_GRASS_GROUND"))
            {
                // IslandLawn uses material slot zero for the meadow. Leave other surfaces alone.
                ground=terrain;
                originalGroundProps=new MaterialPropertyBlock();
                ground.GetPropertyBlock(originalGroundProps,0);
                groundProps=new MaterialPropertyBlock();
                ground.GetPropertyBlock(groundProps,0);
            }
            builtFade=beachFade;
            tiles=new Tile[lawn.centers.Count];
            for(int i=0;i<tiles.Length;i++)
                tiles[i]=new Tile { center=lawn.centers[i], levels=new Mesh[3] };
            if (!Application.IsPlaying(gameObject))
            {
                PreviewIsland();
                RenderPipelineManager.beginCameraRendering += PreviewFlowers;
            }
            else GetComponent<MeshFilter>().sharedMesh=null;
            return;
        }
        if (Application.IsPlaying(gameObject))
        {
            GetComponent<MeshFilter>().sharedMesh = null;
            tiles = new Tile[walkthroughInput ? 1 : Grid*Grid];
            for (int i=0; i<tiles.Length; i++)
            {
                var center = walkthroughInput ? Vector3.zero : new Vector3(i%Grid*2-9,0,i/Grid*2-9);
                var go = new GameObject($"Grass {i}") { layer=gameObject.layer, hideFlags=HideFlags.DontSave };
                go.transform.SetParent(transform,false);
                var tile = tiles[i] = new Tile {
                    center=center, filter=go.AddComponent<MeshFilter>(), renderer=go.AddComponent<MeshRenderer>(),
                    levels=new[] {
                        Build(center,2,i+37,1300,4,1),
                        Build(center,2,i+37,845,2,1.42f),
                        Build(center,2,i+37,520,1,2.35f)
                    }
                };
                tile.renderer.sharedMaterial=field.sharedMaterial;
                tile.renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
        }
        else
        {
            blades=walkthroughInput ? Build(Vector3.zero,2,37,1300,4,1) : Build(Vector3.zero,20,37,130000,4,1);
            GetComponent<MeshFilter>().sharedMesh=blades;
        }
        if (duck && view) Apply();
    }

    // Identical random sequence keeps the surviving blades rooted in place across levels.
    Mesh Build(Vector3 center, float size, int randomSeed, int count, int segments, float width, int split=0)
    {
        int stride = segments*2+1;
        var vertices = new Vector3[count * stride];
        var uv = new Vector3[vertices.Length];
        var roots = lawn==null ? null : new Vector3[vertices.Length];
        var indices = new int[count * (stride-2)*3];
        var rng = new System.Random(randomSeed);
        float Rand() => (float)rng.NextDouble();
        int k = 0, planted=0;
        for (int i = 0; i < count; i++)
        {
            var root = center + new Vector3(Rand()-.5f, 0, Rand()-.5f)*size;
            float angle = Rand()*Mathf.PI;
            var side = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle)) * (.022f+.021f*Rand());
            float seed = Rand();
            float height = (.22f+.29f*Rand()) * (.6f+.8f*Mathf.PerlinNoise(root.x*.48f+23,root.z*.48f+15));
            if (lawn != null)
            {
                if (!lawn.Place(ref root,Rand(),beachFade,out float scale)) continue;
                side*=Mathf.Sqrt(scale);
                height*=scale;
            }
            for (int j=0; j<stride; j++)
            {
                int v = planted*stride+j;
                float t = (j/2)/(float)segments;
                vertices[v] = root + Vector3.up*(t*height) + side*((j%2*2-1)*(1-t*t)*width);
                uv[v] = new Vector3(seed,t,t*height);
                if (roots!=null) roots[v]=new Vector3(root.x,root.z,i<split ? 0 : 1);
                if (j>=stride-2) continue;
                indices[k++] = v;
                indices[k++] = v+1+j%2;
                indices[k++] = v+2-j%2;
            }
            planted++;
        }
        var mesh = new Mesh { name="Meadow", hideFlags=HideFlags.DontSave,
            indexFormat=vertices.Length>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices,0,planted*stride);
        mesh.SetUVs(0,uv,0,planted*stride);
        if (roots!=null) mesh.SetUVs(1,roots,0,planted*stride);
        mesh.SetTriangles(indices,0,k,0);
        var bounds=mesh.bounds;
        bounds.Expand(2);
        mesh.bounds=bounds;
        if (lawn==null || Application.IsPlaying(gameObject)) mesh.UploadMeshData(true);
        return mesh;
    }

    Mesh IslandMesh(Tile tile,int level)
    {
        var p=tile.center;
        // Independent groups stay in place as other groups fade out.
        int seed=37+(int)p.x*12347+(int)p.z*73+level*1000003;
        return level switch {
            0 => Build(p,4,seed,2700,4,1,1400),
            1 => Build(p,4,seed,1750,2,1,1000),
            _ => Build(p,4,seed,750,2,1,410)
        };
    }

    void DrawIsland(Transform eye, Vector4 ranges)
    {
        float a=ranges.x, b=ranges.y, c=ranges.z;
        float mid=b-a, end=c-b;
        // Two overlapping disappearance intervals per mesh, in metres.
        fadeRanges[0]=new Vector4(a,a+.22f*mid,a+.11f*mid,a+.40f*mid);
        fadeRanges[1]=new Vector4(a+.25f*mid,a+.65f*mid,a+.46f*mid,b);
        fadeRanges[2]=new Vector4(a+.78f*mid,b+.38f*end,b+.2f*end,c);
        var camera=eye.GetComponent<Camera>();
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        props.SetVector("_LodView",ranges);
        flowers?.Draw(camera,planes,props,gameObject.layer,c);
        var material=field.sharedMaterial;
        foreach(var tile in tiles)
        {
            var bounds=new Bounds(tile.center,new Vector3(6,14,6));
            float distance=Mathf.Sqrt(bounds.SqrDistance(eye.position));
            bool visible=distance<c && GeometryUtility.TestPlanesAABB(planes,bounds);
            for(int i=2;i>=0;i--)
            {
                var range=fadeRanges[i];
                var mesh=tile.levels[i];
                if(mesh && (builtFade!=beachFade || distance>range.w+14))
                {
                    Destroy(mesh);
                    tile.levels[i]=mesh=null;
                }
                if(!visible || distance>=range.w) continue;
                if(!mesh) tile.levels[i]=mesh=IslandMesh(tile,i);
                if(mesh.vertexCount==0) continue;
                props.SetVector("_FadeRanges",range);
                Graphics.RenderMesh(new RenderParams(material) {
                    matProps=props,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=true,
                    worldBounds=mesh.bounds,layer=gameObject.layer
                },mesh,0,Matrix4x4.identity);
            }
        }
        builtFade=beachFade;
    }

    void PreviewIsland()
    {
        var parts=new System.Collections.Generic.List<CombineInstance>();
        foreach(var tile in tiles)
        {
            // Keep the entire island visible to the editor, even outside the play camera.
            var eye=walkthroughCamera && !freeCamera ? walkthroughCamera.transform : view;
            float d=Vector3.Distance(eye.position,tile.center);
            if (d<=nearDistance)
            {
                for(int i=0;i<3;i++) AddPart(IslandMesh(tile,i));
            }
            else
            {
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(nearDistance,farDistance,d));
                var p=tile.center;
                AddPart(Build(p,4,37+(int)p.x*12347+(int)p.z*73,
                    Mathf.RoundToInt(Mathf.Lerp(2600,610,fade)),fade>.8f ? 1 : 2,1.4f+1.45f*fade));
            }
        }
        void AddPart(Mesh part)
        {
            if(part.vertexCount>0) parts.Add(new CombineInstance { mesh=part });
            else DestroyImmediate(part);
        }
        blades=new Mesh {name="Island grass preview",hideFlags=HideFlags.DontSave,indexFormat=IndexFormat.UInt32};
        blades.CombineMeshes(parts.ToArray(),true,false);
        foreach(var part in parts) DestroyImmediate(part.mesh);
        blades.UploadMeshData(true);
        GetComponent<MeshFilter>().sharedMesh=blades;
    }

    void PreviewFlowers(ScriptableRenderContext context, Camera camera)
    {
        if (flowers==null || (camera.cameraType!=CameraType.SceneView && camera.cameraType!=CameraType.Game)) return;
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        flowers.Draw(camera,planes,props,gameObject.layer,drawDistance);
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= PreviewFlowers;
        flowers?.Release();
        flowers=null;
        clearings=null;
        if (ground)
            ground.SetPropertyBlock(originalGroundProps.isEmpty ? null : originalGroundProps,0);
        ground=null;
        originalGroundProps=groundProps=null;
        if (blades) DestroyImmediate(blades);
        lawn=null;
        if (tiles == null) return;
        foreach (var tile in tiles)
        {
            foreach (var mesh in tile.levels) if(mesh) Destroy(mesh);
            if (tile.filter) Destroy(tile.filter.gameObject);
        }
        tiles=null;
    }

    void Fly(Keyboard key, Vector3 input, float dt)
    {
        var mouse = Mouse.current;
        float scroll = 0;
        if (mouse != null)
        {
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
                var angles = view.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0, angles.x) - delta.y, -89, 89);
                view.rotation = Quaternion.Euler(pitch, angles.y + delta.x, 0);
            }
            scroll = Mathf.Clamp(mouse.scroll.ReadValue().y, -1, 1);
        }
        float lift = key == null ? 0 : key.eKey.ReadValue() - key.qKey.ReadValue();
        float speed = cameraSpeed * (key != null && key.shiftKey.isPressed ? 3 : 1);
        var direction = view.TransformDirection(input) + Vector3.up * lift;
        var position = view.position + direction.normalized * (speed * dt) + view.forward * (scroll * .6f);
        position.y = Mathf.Max(.15f, position.y);
        view.position = position;
    }

    void Update()
    {
        if (!duck || !view) return;
        if (gameplay && Application.IsPlaying(gameObject)) return;
        if (Application.IsPlaying(gameObject))
        {
            var key = Keyboard.current;
            Vector3 move = Vector3.zero;
            if (key != null)
            {
                if (!walkthroughInput && key.spaceKey.wasPressedThisFrame) automatic = !automatic;
                if (key.tabKey.wasPressedThisFrame) freeCamera = !freeCamera;
                if (!walkthroughInput && key.cKey.wasPressedThisFrame)
                {
                    freeCamera = false;
                    wide = !wide;
                }
                if (key.lKey.wasPressedThisFrame) showLod = !showLod;
                if (key.fKey.wasPressedThisFrame) calm = !calm;
                move = new Vector3(key.dKey.ReadValue()-key.aKey.ReadValue(),0,key.wKey.ReadValue()-key.sKey.ReadValue());
                if (!freeCamera && move != Vector3.zero) automatic = false;
            }
            float dt = Time.deltaTime;
            if (freeCamera)
            {
                Fly(key, move, dt);
                move = Vector3.zero;
            }
            clock += dt;
            if (walkthroughInput)
            {
                if (walkthroughInput.enabled == freeCamera)
                {
                    walkthroughInput.enabled = !freeCamera;
                    walkthroughCamera.gameObject.SetActive(!freeCamera);
                    view.gameObject.SetActive(freeCamera);
                }
                RecordTrail();
                Apply();
                return;
            }
            var p = duck.position;
            var target = p + move.normalized*dt*3;
            if (automatic && !freeCamera)
            {
                phase += dt*.64f;
                target = Vector3.MoveTowards(p,new Vector3(4*Mathf.Sin(phase),0,2*Mathf.Sin(2*phase)),dt*3.7f);
            }
            target.x = Mathf.Clamp(target.x,-8,8);
            target.z = Mathf.Clamp(target.z,-7,7);
            if ((target-p).sqrMagnitude > .000001f)
                duck.rotation = Quaternion.Slerp(duck.rotation, Quaternion.LookRotation(target-p), 12*dt);
            duck.position = target;
            RecordTrail();
            if (!freeCamera)
            {
                view.position = wide ? new Vector3(0,9,-13) : target + new Vector3(0,1.65f,-3.65f);
                view.LookAt(wide ? Vector3.zero : target + Vector3.up*.46f);
            }
        }
        Apply();
    }

    void LateUpdate()
    {
        if (!gameplay || !Application.IsPlaying(gameObject) || !duck || !view) return;
        clock+=Time.deltaTime;
        RecordTrail();
        Apply();
    }

    void RecordTrail()
    {
        if (clock < sample) return;
        System.Array.Copy(path,0,path,1,path.Length-1);
        sample = clock+.09f;
    }

    void Apply()
    {
        props.Clear();
        path[0] = new Vector4(duck.position.x,duck.position.z,1,0);
        for (int i=1; i<path.Length; i++)
            path[i].z = path[i].z > 0 ? 1-i/(float)path.Length : 0;
        props.SetVectorArray("_Trail",path);
        props.SetFloat("_Radius",radius);
        props.SetFloat("_Wind",calm ? 0 : wind);
        float angle = direction * Mathf.Deg2Rad;
        var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        if (Application.IsPlaying(gameObject) && !calm && wind > 0)
        {
            float distance = speed * Time.deltaTime;
            windOffset += axis * distance;
            flutterPhase += distance * (4f / 1.75f);
        }
        var flow=new Vector4(axis.x, axis.y, windOffset.x, windOffset.y);
        var waves=new Vector4(1f / Mathf.Max(.2f, waveSize), gustStrength, flutter, flutterPhase);
        props.SetVector("_Flow",flow);
        props.SetVector("_Waves",waves);
        float mid=Mathf.Max(nearDistance+8,farDistance);
        var ranges=new Vector4(nearDistance,mid,Mathf.Max(mid+8,drawDistance),showLod ? 1 : 0);
        if (lawn!=null && gameplay)
        {
            if (flowers!=null && (flowers.Density!=wildflowerDensity || builtFade!=beachFade))
            {
                flowers.Release();
                flowers=null;
            }
            if (wildflowerDensity>0 && flowers==null)
                flowers=new WildflowerMeadow(lawn,ButterflyClearings,wildflowerDensity,beachFade);
        }
        if (ground)
        {
            var palette=field.sharedMaterial;
            foreach (int id in Palette) groundProps.SetColor(id,palette.GetColor(id));
            groundProps.SetFloat("_Variation",palette.GetFloat("_Variation"));
            groundProps.SetVector("_LodView",ranges);
            groundProps.SetVector("_Flow",flow);
            groundProps.SetVector("_Waves",waves);
            groundProps.SetFloat("_Wind",calm ? 0 : wind);
            ground.SetPropertyBlock(groundProps,0);
        }
        if (tiles == null || (lawn!=null && !Application.IsPlaying(gameObject)))
        {
            if (lawn!=null && builtFade!=beachFade)
            {
                builtFade=beachFade;
                DestroyImmediate(blades);
                PreviewIsland();
            }
            field.SetPropertyBlock(props);
            return;
        }
        float far = Mathf.Max(nearDistance,farDistance);
        var eye = walkthroughInput && !freeCamera ? walkthroughCamera.transform : view;
        if (lawn!=null)
        {
            DrawIsland(eye,ranges);
            return;
        }
        foreach (var tile in tiles)
        {
            float d = Vector3.Distance(eye.position,transform.TransformPoint(tile.center));
            // Keep a small dead band to avoid flicker at the thresholds.
            float margin = tile.current < 0 ? 0 : .35f;
            int level = d < nearDistance + (tile.current==0 ? margin : -margin) ? 0 :
                        d < far + (tile.current==2 ? -margin : margin) ? 1 : 2;
            if (level != tile.current)
            {
                tile.filter.sharedMesh=tile.levels[level];
                tile.current=level;
            }
            if (showLod)
            {
                Color tint = level == 0 ? Color.green : level == 1 ? Color.yellow : Color.red;
                props.SetColor("_Tip", tint);
                props.SetColor("_Root", tint * .6f);
            }
            tile.renderer.SetPropertyBlock(props);
        }
    }
}
