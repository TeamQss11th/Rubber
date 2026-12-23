using UnityEngine;
using UnityEditor;
using System.Linq;
using System.Collections.Generic;

namespace Rubber.EditorTools
{
    public static class ShoreLimestone
    {
        const string Folder = "Assets/_Project/Art/MapIsland/";
        // Blend four noise windows to keep the tile continuous, including derivatives.
        static float Noise(float x,float y,float f)
        {
            float u=x-Mathf.Floor(x), v=y-Mathf.Floor(y);
            float a=u*f+73, b=v*f+19;
            float h=Mathf.SmoothStep(0,1,u);
            return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(a,b),Mathf.PerlinNoise(a-f,b),h),
                Mathf.Lerp(Mathf.PerlinNoise(a,b-f),Mathf.PerlinNoise(a-f,b-f),h),Mathf.SmoothStep(0,1,v));
        }

        static float Fissure(float x,float y)
        {
            float first=9, second=9;
            int ix=Mathf.FloorToInt(x), iy=Mathf.FloorToInt(y);
            for(int j=iy-1;j<=iy+1;j++)
            for(int i=ix-1;i<=ix+1;i++)
            {
                int seed=(i+70)%7*137+(j+70)%7*89;
                float dx=x-i-.5f-.36f*Mathf.Sin(seed*7.2f);
                float dy=y-j-.5f-.36f*Mathf.Cos(seed*3.7f);
                float dist=dx*dx+dy*dy;
                if(dist<first){second=first;first=dist;}
                else second=Mathf.Min(dist,second);
            }
            return Mathf.Sqrt(second)-Mathf.Sqrt(first);
        }

        [MenuItem("Rubber/Coast/Rebuild limestone texture")]
        public static void Texture()
        {
            const int n=1024;
            var height=new float[n*n];
            var pixels=new Color[n*n];
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                float x=i/(float)n,y=j/(float)n;
                float f=0, amplitude=.48f;
                for(int k=8;k<=512;k*=2){f+=(Noise(x,y,k)-.5f)*amplitude;amplitude*=.72f;}
                float a=Noise(x,y,4)-.5f;
                float b=Noise(y,x,5)-.5f;
                float crack=Fissure(x*7+a*.74f+f*.47f,y*7+b*.7f+f*.35f);
                float seam=Mathf.Exp(-crack*33)*Mathf.SmoothStep(0,1,Mathf.Clamp01(.55f-a*2+f));
                float strata=Mathf.Sin(2*Mathf.PI*(y*12+b*.8f+f*.32f));
                float tone=.51f+a*.41f+f*1.22f+.052f*strata-.18f*seam;
                height[j*n+i]=tone-.24f*seam;
                pixels[j*n+i]=new Color(0,0,tone,Mathf.Clamp01(.97f-seam*.86f+f*.55f));
            }
            float H(int x,int y)=>height[((y+n)%n)*n+(x+n)%n];
            for(int j=0;j<n;j++)
            for(int i=0;i<n;i++)
            {
                pixels[j*n+i].r=.5f+(H(i+1,j)-H(i-1,j))*1.65f;
                pixels[j*n+i].g=.5f+(H(i,j+1)-H(i,j-1))*1.65f;
            }
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false,true);
            tex.SetPixels(pixels);tex.Apply();
            string path=Folder+"ShoreStrata.png";
            System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.alphaIsTransparency=false;
            importer.mipmapEnabled=true;
            importer.filterMode=FilterMode.Trilinear;
            importer.SaveAndReimport();
        }

        sealed class Geometry
        {
            public readonly List<Vector3> points=new();
            public readonly List<int> indices=new();
            // Separate faces keep a plane flat under grazing light. The bevel catches the sun.
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int k=points.Count;
                points.AddRange(new[]{a,b,c,d});
                indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
            }

            public void Slab(Vector3 p,Vector3 scale,float yaw,float seed)
            {
                float tilt=scale.y>1?14:4;
                var rot=Quaternion.Euler(tilt*Mathf.Sin(seed),yaw,tilt*Mathf.Cos(seed));
                float N(int i)=>Mathf.Sin(seed*3.23f+i*17.3f);
                // Two joint directions with unequally chipped corners.
                Vector2[] outline={
                    new(-1,-.6f+.24f*N(1)), new(-.63f+.27f*N(2),-1),
                    new(.68f+.22f*N(3),-.93f), new(1,-.46f+.3f*N(4)),
                    new(.94f,.64f+.23f*N(5)), new(.55f+.32f*N(6),1),
                    new(-.71f+.21f*N(7),.96f), new(-.97f,.53f+.34f*N(8))};
                Vector3 Point(int i,int ring)
                {
                    var q=outline[i];
                    float h=ring==0?-1:ring==1?.72f+.13f*N(i+15):1;
                    float r=ring==0?(scale.y>1?1.36f:1)+.11f*N(i+9):ring==1?1:.925f+.045f*N(i);
                    var local=new Vector3((q.x+.22f*q.y*N(20))*r+.084f*h*N(11),h,q.y*r+.07f*h*N(13));
                    return p+rot*Vector3.Scale(local,scale);
                }
                for(int i=0;i<8;i++)
                {
                    int j=(i+1)%8;
                    for(int l=0;l<2;l++)Quad(Point(i,l),Point(i,l+1),Point(j,l+1),Point(j,l));
                    int k=points.Count;
                    points.AddRange(new[]{p+rot*Vector3.up*scale.y,Point(j,2),Point(i,2),
                        p-rot*Vector3.up*scale.y,Point(i,0),Point(j,0)});
                    indices.AddRange(new[]{k,k+1,k+2,k+3,k+4,k+5});
                }
            }

            public Mesh Save(string name)
            {
                string path=Folder+name+".asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh){mesh=new Mesh{name=name};AssetDatabase.CreateAsset(mesh,path);}
                mesh.Clear();
                mesh.indexFormat=points.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(points);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
                EditorUtility.SetDirty(mesh);
                return mesh;
            }
        }

        // Split the actual walk surface along bedding planes. A boundary vertex
        // never moves, so adjoining lawn, paths and beach keep their original edges.
        static void CutBeds()
        {
            var ground=GameObject.Find("Island terrain - lawns, rock and promenade");
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"JoinedReviewWalkSurface.asset");
            var current=ground.GetComponent<MeshFilter>().sharedMesh;
            string path=Folder+"ShoreBedrock.asset";
            if(!source || (current!=source && AssetDatabase.GetAssetPath(current)!=path))
                throw new System.InvalidOperationException("Check island source before cutting beds.");
            var p=source.vertices.ToList();
            var normals=source.normals.ToList();
            var colors=source.colors.ToList();
            var uv=source.uv.ToList();
            // The lookout has two isolated six-triangle grass scraps in a depression.
            var hollow=new Vector2(-32.65f,-61.65f);
            float Distance(Vector3 v)=>Vector2.Distance(new Vector2(v.x,v.z),hollow);
            var turf=source.GetTriangles(0);
            var lawn=new List<int>();
            var bedFaces=source.GetTriangles(1).ToList();
            for(int k=0;k<turf.Length;k+=3)
            {
                bool scrap=Distance(p[turf[k]])<1.5f && Distance(p[turf[k+1]])<1.5f && Distance(p[turf[k+2]])<1.5f;
                for(int j=0;j<3;j++)(scrap?bedFaces:lawn).Add(turf[k+j]);
            }
            var rock=bedFaces.ToArray();
            var rim=rock.Distinct().Select(i=>p[i]).Where(v=>Distance(v)>4&&Distance(v)<6).ToArray();
            foreach(int i in rock.Distinct())
            {
                var v=p[i];
                if(Distance(v)>=4.8f || v.y<2)continue;
                float sum=0,weights=0;
                foreach(var u in rim)
                {
                    float w=1/(.2f+(u.x-v.x)*(u.x-v.x)+(u.z-v.z)*(u.z-v.z));
                    weights+=w;sum+=w*u.y;
                }
                if(weights>0)v.y=Mathf.Lerp(v.y,sum/weights,Mathf.SmoothStep(1,0,Mathf.InverseLerp(2,4.8f,Distance(v))));
                p[i]=v;
            }
            var locked=new HashSet<Vector3>();
            for(int k=0;k<source.subMeshCount;k++)
                if(k!=1)foreach(int i in k==0?lawn.ToArray():source.GetTriangles(k))locked.Add(p[i]);
            var edges=new Dictionary<(int,int),int>();
            for(int k=0;k<rock.Length;k++)
            {
                int a=rock[k],b=rock[k%3==2?k-2:k+1];
                var e=(Mathf.Min(a,b),Mathf.Max(a,b));
                edges.TryGetValue(e,out int count);
                edges[e]=count+1;
            }
            foreach(var e in edges)if(e.Value==1)
            {
                locked.Add(p[e.Key.Item1]);
                locked.Add(p[e.Key.Item2]);
            }
            // A low regional dip and two intersecting sets of joints break up contour lines.
            const float spacing=.63f;
            float Bed(Vector3 v)
            {
                float a=v.x*.68f+v.z*.73f, b=v.z*.68f-v.x*.73f;
                float Fold(float x)=>Mathf.Abs(Mathf.Repeat(x,2)-1)-.5f;
                return (v.y+.038f*a+.024f*b+.47f*Fold(b*.127f)+.26f*Fold(a*.22f)
                    +.22f*Mathf.PerlinNoise(v.x*.26f+30,v.z*.26f+31))/spacing;
            }
            var output=new List<int>();
            var bed=p.Select(Bed).ToArray();
            var strength=p.Select(v=>locked.Contains(v)?0f:Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1.7f,v.y))).ToArray();
            var polygon=new List<(Vector3 v,float h,float weight)>();
            var piece=new List<(Vector3 v,float h,float weight)>();
            void Clip(float cut,bool above)
            {
                piece.Clear();
                if(polygon.Count==0)return;
                var a=polygon[polygon.Count-1];
                foreach(var b in polygon)
                {
                    if((a.h<cut && b.h>cut)||(a.h>cut && b.h<cut))
                    {
                        float t=(cut-a.h)/(b.h-a.h);
                        piece.Add((Vector3.Lerp(a.v,b.v,t),cut,Mathf.Lerp(a.weight,b.weight,t)));
                    }
                    if(above?b.h>=cut:b.h<=cut)piece.Add(b);
                    a=b;
                }
                (polygon,piece)=(piece,polygon);
            }
            Vector3 Shape((Vector3 v,float h,float weight) a)
            {
                float f=a.h-Mathf.Floor(a.h);
                float step=Mathf.InverseLerp(.69f,.91f,f);
                a.v.y+=a.weight*spacing*.68f*(step-f+.30f);
                return a.v;
            }
            for(int k=0;k<rock.Length;k+=3)
            {
                int a=rock[k],b=rock[k+1],c=rock[k+2];
                float lo=Mathf.Min(bed[a],bed[b],bed[c]),hi=Mathf.Max(bed[a],bed[b],bed[c]);
                for(int layer=Mathf.FloorToInt(lo);layer<=Mathf.FloorToInt(hi+.09f);layer++)
                for(int band=0;band<2;band++)
                {
                    float low=band==0?(layer-1)+.91f:layer+.69f;
                    float high=layer+(band==0?.69f:.91f);
                    if(high<=lo||low>hi)continue;
                    polygon.Clear();
                    for(int j=k;j<k+3;j++){int idx=rock[j];polygon.Add((p[idx],bed[idx],strength[idx]));}
                    Clip(low,true);Clip(high,false);
                    for(int j=2;j<polygon.Count;j++)
                    {
                        var x=Shape(polygon[0]);var y=Shape(polygon[j-1]);var z=Shape(polygon[j]);
                        var normal=Vector3.Cross(y-x,z-x);
                        if(normal.sqrMagnitude<1e-13f)continue;
                        normal/=normal.magnitude;
                        void Add(Vector3 v)
                        {
                            output.Add(p.Count);p.Add(v);normals.Add(normal);
                            colors.Add(Color.white);uv.Add(new Vector2(v.x,v.z));
                        }
                        Add(x);Add(y);Add(z);
                    }
                }
            }
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh{name="ShoreBedrock"};AssetDatabase.CreateAsset(mesh,path);}
            mesh.Clear(false);
            mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.subMeshCount=source.subMeshCount;
            for(int i=0;i<mesh.subMeshCount;i++)mesh.SetTriangles(i==1?output.ToArray():i==0?lawn.ToArray():source.GetTriangles(i),i);
            mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssetIfDirty(mesh);
            var filter=ground.GetComponent<MeshFilter>();
            var collider=ground.GetComponent<MeshCollider>();
            filter.sharedMesh=mesh;collider.sharedMesh=null;collider.sharedMesh=mesh;
            EditorUtility.SetDirty(filter);EditorUtility.SetDirty(collider);
        }

        [MenuItem("Rubber/Coast/Build GameplayScene rocks")]
        public static void Build()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="GameplayScene"||Application.isPlaying||Lightmapping.isRunning)
                throw new System.InvalidOperationException("Open GameplayScene in edit mode outside a bake.");
            var previous=GameObject.Find("Shore blocks - ledges");
            var oldCollider=previous?previous.GetComponent<MeshCollider>():null;
            // Exclude the old ledges from raycasts and detach before clearing the mesh.
            var oldMesh=oldCollider?oldCollider.sharedMesh:null;
            if(oldCollider)oldCollider.sharedMesh=null;
            try { Generate(scene); }
            finally { if(oldCollider && !oldCollider.sharedMesh)oldCollider.sharedMesh=oldMesh; }
        }

        static void Generate(UnityEngine.SceneManagement.Scene scene)
        {
            var shader=Shader.Find("Rubber/Shore Limestone");
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"ShoreStrata.png");
            if(!texture||!shader||ShaderUtil.ShaderHasError(shader))throw new System.InvalidOperationException("Check limestone shader and texture.");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"ShoreLimestone.mat");
            if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,Folder+"ShoreLimestone.mat");}
            mat.SetTexture("_Stone",texture);
            EditorUtility.SetDirty(mat);
            CutBeds();
            var surfaces=new Dictionary<MeshCollider,(long start,long end)>();
            foreach(var renderer in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>()))
            {
                if(!renderer.enabled||renderer.name.StartsWith("Villa terraces")||renderer.name.StartsWith("Beach bar")||renderer.name.StartsWith("Shore blocks"))continue;
                var materials=renderer.sharedMaterials;
                int i=System.Array.FindIndex(materials,m=>m&&(m.name=="CoastalRock"||m.name=="CoastalRockLined"||m==mat));
                if(i<0)continue;
                if(materials[i]!=mat)
                {
                    Undo.RecordObject(renderer,"Coastal stone");
                    materials[i]=mat;
                    renderer.sharedMaterials=materials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
                var collider=renderer.GetComponent<MeshCollider>();
                if(!collider||!collider.enabled||renderer.name=="Shore stone")continue;
                var mesh=collider.sharedMesh;
                surfaces[collider]=(mesh.GetIndexStart(i)/3,(mesh.GetIndexStart(i)+mesh.GetIndexCount(i))/3);
            }
            Physics.SyncTransforms();
            bool Rock(float x,float z,out RaycastHit hit)
            {
                if(!Physics.Raycast(new Vector3(x,22,z),Vector3.down,out hit,23,~0,QueryTriggerInteraction.Ignore))return false;
                return hit.collider is MeshCollider mc && surfaces.TryGetValue(mc,out var range)
                    && hit.triangleIndex>=range.start && hit.triangleIndex<range.end;
            }
            var rng=new System.Random(7245);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
            var main=new Geometry();
            // Trace the waterline. Sections follow the same beds across neighbouring rock faces.
            const int samples=800;
            Vector3[] last=null;
            Vector3 previousHit=default;
            int sections=0;
            float nextJoint=0;
            bool open=false;
            void CloseEnd(Vector3[] profile,bool reverse)
            {
                // Stitch each height interval back into the terrain at gaps and coves.
                for(int j=1;j<profile.Length-2;j++)
                {
                    var a=profile[j];var b=profile[j+1];
                    var c=profile[0];c.y=b.y;
                    var d=profile[0];d.y=a.y;
                    if(reverse)main.Quad(d,c,b,a);
                    else main.Quad(a,b,c,d);
                }
            }
            for(int i=0;i<=samples;i++)
            {
                var radial=Quaternion.Euler(0,(i%samples)*(360f/samples),0)*Vector3.forward;
                var origin=new Vector3(9,.02f,4)+radial*152;
                if(!Physics.Raycast(origin,-radial,out var hit,116,~0,QueryTriggerInteraction.Ignore)
                    || !(hit.collider is MeshCollider mc) || !surfaces.TryGetValue(mc,out var range)
                    || hit.triangleIndex<range.start || hit.triangleIndex>=range.end || hit.normal.y>.78f)
                {if(open)CloseEnd(last,false);open=false;last=null;continue;}
                var foot=hit.point;
                float top=1.45f;
                for(int k=0;k<6;k++)
                {
                    var q=foot-radial*(.24f+k*.38f);
                    if(Rock(q.x,q.z,out var crest))top=Mathf.Max(top,crest.point.y);
                }
                float NoiseAt(float f)=>Mathf.PerlinNoise(foot.x*f+55,foot.z*f+29);
                float cliff=top+.085f+.14f*NoiseAt(.53f);
                float run=.65f+1.8f*NoiseAt(.086f)+.4f*NoiseAt(.49f);
                float joint=NoiseAt(.71f);
                float bed=.18f+.35f*NoiseAt(.11f);
                float cut=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.49f,.76f,joint));
                float edge=run*(1-.47f*cut);
                Vector3 V(float r,float y)=>new Vector3(foot.x,y,foot.z)+radial*r;
                float upper=cliff*(.62f+.19f*NoiseAt(.114f));
                float middle=Mathf.Clamp(cliff*(.23f+.21f*NoiseAt(.073f)),.49f,upper-.35f);
                float lip=edge*(.34f+1.25f*NoiseAt(.153f))+.18f;
                float cleft=Mathf.Lerp(.08f,.6f,NoiseAt(.33f));
                float low=run*(.65f+1.38f*NoiseAt(.17f));
                float Tie(float r,float fallback)
                {
                    var q=foot-radial*r;
                    return Rock(q.x,q.z,out var contact)?contact.point.y:fallback;
                }
                float back=Tie(2.1f,cliff-.24f)-.18f;
                float shoulder=Mathf.Lerp(Tie(.73f,back),cliff,.47f);
                var section=new[]{
                    V(-2.1f,back),V(-.73f,shoulder),V(edge*.68f,cliff),
                    V(edge*.76f,cliff-.11f),V(edge*.62f,upper),
                    V(lip,upper-.06f),V(lip+.06f,upper-.16f),
                    V(lip-cleft,middle+.1f),V(lip-cleft-.17f,middle),
                    V(low*.89f,middle-.055f),V(low*.94f,middle-.17f),
                    V(low*.8f,bed*.6f-.18f),V(low*1.09f,bed*.6f-.26f),
                    V(low*1.12f,bed*.6f-.35f),V(low*1.04f,-.43f),
                    V(low*.69f,-.63f),V(low*.65f,-1.65f),V(-2.1f,-1.65f)};
                bool link=last!=null && (foot-previousHit).sqrMagnitude<5 && Mathf.Abs(cliff-last[2].y)<1.65f;
                if(link)
                {
                    if(!open)CloseEnd(last,true);
                    open=true;
                    for(int a=0;a<section.Length-1;a++)
                        main.Quad(last[a],last[a+1],section[a+1],section[a]);
                    // Detached fins cross several beds. Keep the top of each fin embedded in the bank.
                    nextJoint-=Vector3.Distance(foot,previousHit);
                    if(nextJoint<=0)
                    {
                        float yaw=Mathf.Atan2(radial.x,radial.z)*Mathf.Rad2Deg+R(-18,18);
                        float crest=R(.24f,.82f)*cliff;
                        float halfHeight=(crest+1.25f)*.5f;
                        float width=R(.93f,2.28f)+halfHeight*.28f;
                        main.Slab(V(low*.63f,crest-halfHeight),new Vector3(width,halfHeight,low*.72f),yaw,R(0,95));
                        if(R(0,1)>.36f)
                        {
                            var shift=Vector3.Cross(Vector3.up,radial)*width*.82f;
                            main.Slab(V(low*.93f,-.32f)+shift,new Vector3(width*.93f,R(.56f,1.19f),low*.62f),yaw+R(-21,21),R(0,95));
                        }
                        nextJoint=R(2.5f,9.5f);
                    }
                    sections++;
                }
                else if(open){CloseEnd(last,false);open=false;}
                last=section;
                previousHit=foot;
            }
            if(open)CloseEnd(last,false);
            if(sections==0)throw new System.InvalidOperationException("No exposed coast found.");
            void Install(string name,Geometry geo)
            {
                var go=GameObject.Find(name);
                if(!go){go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));Undo.RegisterCreatedObjectUndo(go,"Add coastal stones");}
                go.GetComponent<MeshFilter>().sharedMesh=geo.Save(name);
                go.GetComponent<MeshRenderer>().sharedMaterial=mat;
            }
            Install("Shore blocks - ledges",main);
            var legacy=GameObject.Find("Shore blocks - gravel");
            if(legacy)legacy.SetActive(false);
            var ledges=GameObject.Find("Shore blocks - ledges");
            if(!ledges.TryGetComponent<MeshCollider>(out var solid))solid=Undo.AddComponent<MeshCollider>(ledges);
            AssetDatabase.SaveAssetIfDirty(mat);
            AssetDatabase.SaveAssetIfDirty(GameObject.Find("Shore blocks - ledges").GetComponent<MeshFilter>().sharedMesh);
            solid.sharedMesh=null;
            solid.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Shore blocks - ledges.asset");
            EditorUtility.SetDirty(solid);
            IslandShoreBlend.Bake();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Coast sections {sections}, triangles {main.indices.Count/3}");
        }
    }
}
