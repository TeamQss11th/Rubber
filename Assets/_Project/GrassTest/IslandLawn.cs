using System.Collections.Generic;
using UnityEngine;

// Grid aligned to the island's world-space floor tiles. Each sample is 25 cm.
internal sealed class IslandLawn
{
    const int Samples = 4;
    public const int Patch = 4;
    readonly int width, depth, left, bottom;
    readonly float[] heights, sand;
    readonly MeshCollider surface;
    readonly int lawnEnd;
    readonly Texture2D shore;
    public readonly List<Vector3> centers = new();
    public int Blocks { get; private set; }

    public IslandLawn(MeshCollider ground, Transform floors, bool entireIsland)
    {
        surface = ground;
        var lawn=ground.GetComponent<Renderer>().sharedMaterials[0];
        if(lawn.HasProperty("_ShoreDistances") && lawn.IsKeywordEnabled("_SHORE_BLEND"))
            shore=lawn.GetTexture("_ShoreDistances") as Texture2D;
        Bounds bounds = ground.bounds;
        left = Mathf.FloorToInt(bounds.min.x/Patch)*Patch;
        bottom = Mathf.FloorToInt(bounds.min.z/Patch)*Patch;
        width = (Mathf.CeilToInt(bounds.max.x)-left)*Samples;
        depth = (Mathf.CeilToInt(bounds.max.z)-bottom)*Samples;
        heights = new float[width*depth];
        sand = new float[heights.Length];
        int endOf(string material)
        {
            var materials = ground.GetComponent<Renderer>().sharedMaterials;
            int end = 0;
            for (int i=0;i<materials.Length;i++)
            {
                end += (int)ground.sharedMesh.GetIndexCount(i)/3;
                if (materials[i].name == material) return end;
            }
            throw new System.InvalidOperationException("Missing island material " + material);
        }
        // JoinedReviewWalkSurface shares its triangle order with the collider.
        lawnEnd = endOf("MeadowEdges");
        int sandStart = endOf("IslandPromenade");
        int sandEnd = endOf("RaisedSand");
        for (int z=0;z<depth;z++)
        for (int x=0;x<width;x++)
        {
            int i=z*width+x;
            sand[i]=1000;
            var ray = new Ray(new Vector3(left+(x+.5f)/Samples,bounds.max.y+1,bottom+(z+.5f)/Samples),Vector3.down);
            if (!ground.Raycast(ray,out var h,bounds.size.y+2)) continue;
            if (h.triangleIndex>=sandStart && h.triangleIndex<sandEnd) sand[i]=0;
            if (h.triangleIndex>=0 && h.triangleIndex<lawnEnd) heights[i]=h.point.y;
        }
        // Two chamfer passes measure distance to sand, including sand outside the tile grid.
        for (int step=1;step>=-1;step-=2)
        for (int j=0;j<sand.Length;j++)
        {
            int i=step==1 ? j : sand.Length-1-j;
            int x=i%width, row=i-step*width;
            if (x-step>=0 && x-step<width) sand[i]=Mathf.Min(sand[i],sand[i-step]+1);
            if (row<0 || row>=sand.Length) continue;
            sand[i]=Mathf.Min(sand[i],sand[row]+1);
            if (x>0) sand[i]=Mathf.Min(sand[i],sand[row-1]+1.4142f);
            if (x+1<width) sand[i]=Mathf.Min(sand[i],sand[row+1]+1.4142f);
        }
        if (entireIsland) ExcludeBuildings(ground);
        var valid=new bool[heights.Length];
        var patches=new HashSet<Vector2Int>();
        foreach (var floor in floors.GetComponentsInChildren<MeshRenderer>())
        {
            if (!floor.name.StartsWith("Floor2x2")) continue;
            var b=floor.bounds;
            bool planted=false;
            for(int z=Mathf.Max(0,Mathf.RoundToInt((b.min.z-bottom)*Samples)); z<depth && z<(b.max.z-bottom)*Samples-.5f; z++)
            for(int x=Mathf.Max(0,Mathf.RoundToInt((b.min.x-left)*Samples)); x<width && x<(b.max.x-left)*Samples-.5f; x++)
            {
                int i=z*width+x;
                if (heights[i]==0 || heights[i]<b.max.y) continue;
                valid[i]=true;
                planted=true;
                patches.Add(new Vector2Int(x/(Samples*Patch),z/(Samples*Patch)));
            }
            if (planted) Blocks++;
        }
        // The palm grove and statue hill have lawn triangles without underlying floor tiles.
        for (int i=0;i<valid.Length;i++)
        {
            if (valid[i] || heights[i]==0) continue;
            if (!entireIsland) { heights[i]=0; continue; }
            int x=i%width, z=i/width;
            patches.Add(new Vector2Int(x/(Samples*Patch),z/(Samples*Patch)));
        }
        foreach (var p in patches)
            centers.Add(new Vector3(left+(p.x+.5f)*Patch,2,bottom+(p.y+.5f)*Patch));
    }

    // The lawn collider extends beneath buildings. Clear roots before creating any LOD.
    void ExcludeBuildings(MeshCollider ground)
    {
        // OnEnable can run before Scene.GetRootGameObjects is available.
        foreach (var renderer in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!renderer.enabled || renderer.gameObject.scene!=ground.gameObject.scene) continue;
            string name=renderer.name;
            bool terrace=name=="Villa terraces - limestone and timber" || name=="Beach bar - level deck and steps";
            bool roof=name.StartsWith("Roof") && !name.StartsWith("RoofLamp");
            bool building=roof || name=="Floating roof" || name=="Foundation" ||
                name=="Limestone sill" || name=="Stone plinth" || name=="PavillonOpen" ||
                name=="PavillonC" || name=="Balcony canopy" || name.StartsWith("Placeholder Deck") ||
                (name.StartsWith("Floor2x2") && renderer.transform.root.name=="Floor");
            if (!building && !terrace) continue;
            var b=renderer.bounds;
            // The terrace is one disconnected mesh covering much of the map.
            // Test its triangles instead of clearing the whole bounding rectangle.
            Collider deck=terrace ? renderer.GetComponent<Collider>() : null;
            if (terrace && !deck) continue;
            float pad=terrace ? 0 : .42f;
            int x0=Mathf.Max(0,Mathf.FloorToInt((b.min.x-left-pad)*Samples));
            int x1=Mathf.Min(width,Mathf.CeilToInt((b.max.x-left+pad)*Samples));
            int z0=Mathf.Max(0,Mathf.FloorToInt((b.min.z-bottom-pad)*Samples));
            int z1=Mathf.Min(depth,Mathf.CeilToInt((b.max.z-bottom+pad)*Samples));
            for (int z=z0;z<z1;z++)
            for (int x=x0;x<x1;x++)
            {
                int i=z*width+x;
                if (heights[i]==0) continue;
                if (terrace)
                {
                    var origin=new Vector3(left+(x+.5f)/Samples,b.max.y+1,bottom+(z+.5f)/Samples);
                    if (!deck.Raycast(new Ray(origin,Vector3.down),out var hit,b.size.y+2) ||
                        hit.point.y<heights[i]-.06f) continue;
                }
                heights[i]=0;
            }
        }
    }

    public bool Place(ref Vector3 root, float roll, float fade, out float scale, bool flower=false)
    {
        scale=1;
        int x=Mathf.FloorToInt((root.x-left)*Samples), z=Mathf.FloorToInt((root.z-bottom)*Samples);
        if (x<0 || x>=width || z<0 || z>=depth) return false;
        int i=z*width+x;
        if (heights[i]==0) return false;
        if (flower && (x==0 || z==0 || x==width-1 || z==depth-1 ||
            heights[i-1]==0 || heights[i+1]==0 || heights[i-width]==0 || heights[i+width]==0)) return false;
        float growth=Mathf.SmoothStep(0,1,sand[i]/(Samples*Mathf.Max(.1f,fade)));
        if(shore && growth>0)
        {
            Color distances=shore.GetPixelBilinear(root.x/224f+.5f,root.z/224f+.5f);
            float margin=distances.g*8;
            growth=Mathf.Min(growth,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,3.55f,distances.b*8)));
            if(margin<2.6f || growth<1)
            {
                float variation=Mathf.PerlinNoise(root.x*.86f+72,root.z*.86f+50)-.5f;
                float rock=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,1.94f,margin+variation*1.22f));
                growth=Mathf.Min(rock,Mathf.Clamp01(growth+variation*growth*(1-growth)*2));
            }
        }
        if ((shore && growth<.07f) || roll > Mathf.Lerp(shore?0:.035f,1,growth)) return false;
        scale=Mathf.Lerp(.18f,1,growth);
        // Resolve the exact slope and reject roots across a material seam.
        var ray=new Ray(new Vector3(root.x,heights[i]+1,root.z),Vector3.down);
        if (!surface.Raycast(ray,out var hit,2) || hit.triangleIndex>=lawnEnd) return false;
        if (flower && (hit.normal.y<.84f || Physics.CheckCapsule(hit.point+Vector3.up*.19f,
            hit.point+Vector3.up*.65f,.14f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))) return false;
        root.y=hit.point.y-.012f;
        return true;
    }
}
