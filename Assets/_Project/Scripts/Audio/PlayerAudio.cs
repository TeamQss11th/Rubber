using Rubber.Gameplay.Ducks;
using Rubber.Gameplay.Player;
using Rubber.World;
using UnityEngine;

internal static class SurfaceAudio
{
    public static string Material(Collider collider, int triangle = -1)
    {
        var renderer = collider.GetComponent<Renderer>();
        string label = collider.name;
        if (renderer)
        {
            var material = renderer.sharedMaterial;
            if (triangle >= 0 && collider is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.subMeshCount > 1)
            {
                var parts = renderer.sharedMaterials;
                for (int i = 0; i < Mathf.Min(parts.Length, mesh.sharedMesh.subMeshCount); i++)
                {
                    var block = mesh.sharedMesh.GetSubMesh(i);
                    int offset = triangle * 3 - block.indexStart;
                    if (offset < 0 || offset >= block.indexCount) continue;
                    material = parts[i];
                    break;
                }
            }
            if (material) label += " " + material.name;
        }
        return label.ToLowerInvariant();
    }

    public static bool Stairs(RaycastHit hit)
    {
        var t = hit.collider.transform;
        string label = t.name;
        if (label.StartsWith("Stairs")) return true;
        if (label == "Beach bar - level deck and steps") return hit.normal.y < .995f;
        return (label == "Walkable slope" || label == "Walking slope") &&
               t.parent && t.parent.name.ToLowerInvariant().Contains("stairs");
    }

    public static string Ground(RaycastHit hit)
    {
        var t = hit.collider.transform;
        if (t.name == "PavillonOpen") return "deck";
        if (t.name == "Stone plinth" && t.parent && t.parent.Find("Teak duckboard")) return "deck";
        string m = Material(hit.collider, hit.triangleIndex);
        if (m.Contains("marble") || m.Contains("mv_floor")) return "marble";
        if (m.Contains("meadow") || m.Contains("grass")) return "grass";
        if (m.Contains("sand")) return "sand";
        if (m.Contains("limestone")) return "lime";
        if (m.Contains("promenade") || m.Contains("path")) return "path";
        if (m.Contains("deck") || m.Contains("teak") || m.Contains("wood") || m.Contains("plank")) return "deck";
        if (m.Contains("tile") || m.Contains("pool")) return "tile";
        if (m.Contains("rock") || m.Contains("cliff") || m.Contains("shale")) return "shale";
        return "marble";
    }
}

[DefaultExecutionOrder(200)]
public sealed class PlayerAudio : MonoBehaviour
{
    PlayerMovement motor;
    PlayerDuckCarrier hands;
    PlayerRest rest;
    Rigidbody body;
    CapsuleCollider capsule;
    IslandDayCycle day;
    GrassMeadow meadow;
    VillaPoolWater[] pools;
    Vector3 last, direction;
    WalkwayFinishes finishes;
    float stride, strideRise, walkDistance, fallSpeed, wetUntil, nextZone, nextDrip, nextWave, nextBird, restBlend;
    Vector3[] coast;
    readonly System.Random weather = new();
    bool moving, wet, grounded, grottoFloor, stairs, stepped;
    internal bool IsWet => wet;
    internal bool InCave { get; private set; }
    // Share the actual footfall phase with the view, even when audio is muted.
    internal float StepPhase { get; private set; }
    internal float WalkSpeed { get; private set; }
    internal bool OnStairs => stairs || stepped;
    bool otherFoot;
    string ground;
    static readonly Vector3 Pond = new(-41, -12.04f, 17);
    static readonly Vector3 Falls = new(-47.6f, -12, 23.55f);

    void Start()
    {
        motor = GetComponent<PlayerMovement>();
        hands = GetComponent<PlayerDuckCarrier>();
        rest = GetComponent<PlayerRest>();
        body = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        day = FindAnyObjectByType<IslandDayCycle>();
        meadow = FindAnyObjectByType<GrassMeadow>();
        pools = FindObjectsByType<VillaPoolWater>();
        finishes = new WalkwayFinishes();
        // The shore barriers trace both beaches and elevated rocky coasts.
        var boundary = GameObject.Find("Island Boundary");
        if (boundary)
        {
            coast = new Vector3[boundary.transform.childCount];
            for (int i = 0; i < coast.Length; i++)
            {
                coast[i] = boundary.transform.GetChild(i).position;
                coast[i].y = -.65f;
            }
        }
        nextBird = Time.time + Range(6, 16);
        nextWave = Time.time + Range(3, 8);
        nextDrip = Time.time + Range(4, 13);
        last = body.position;
    }

    void FixedUpdate()
    {
        var foot = body.position + capsule.center - Vector3.up * (capsule.height * .5f);
        var delta = body.position - last;
        last = body.position;
        float rise = delta.y;
        delta.y = 0;
        float distance = delta.magnitude;
        WalkSpeed = 0;
        if (distance > 1 || Mathf.Abs(rise) > 1)
        {
            stride = strideRise = walkDistance = fallSpeed = 0;
            moving = stepped = grounded = false;
            nextZone = 0;
            return;
        }
        var pool = VillaPoolWater.FindAt(foot + Vector3.up * .1f);
        if (Time.time >= nextZone && motor.IsGrounded) SampleGround(foot);
        InCave = foot.y < -1.6f || grottoFloor;
        bool pond = InCave && Vector3.Distance(foot, Pond) < 11;
        float level = pool ? pool.Height : pond ? Pond.y : InCave ? -100 : -.65f;
        float depth = level - foot.y;
        bool submerged = depth > (wet ? -.018f : .025f);
        if (submerged != wet)
        {
            wet = submerged;
            if (wet)
            {
                Sfx.Play(fallSpeed > 4 ? "water_jump" : "water_in", gain: .23f);
                if (pond) Sfx.Play("pond_touch", gain: .13f);
            }
            else
            {
                Sfx.Play("water_out", gain: .2f);
                Sfx.Play("runoff", gain: .09f, delay: .14f);
                wetUntil = Time.time + 2f;
            }
            stride = strideRise = 0;
            stepped = false;
        }

        bool landed = false;
        if (!motor.IsGrounded)
        {
            fallSpeed = Mathf.Max(fallSpeed, -body.linearVelocity.y);
            // Normal jumps peak at about 8 m/s on the way down. Only long drops get wind.
            float wind = Mathf.InverseLerp(12f, 20f, -body.linearVelocity.y);
            if (!wet && wind > 0) Sfx.Loop("fall", transform, .075f * Mathf.SmoothStep(0, 1, wind), true);
            if (grounded && wet && body.linearVelocity.y > 1) Sfx.Play("water_kick", gain: .16f);
        }
        else
        {
            if (!grounded && !wet && fallSpeed > 3.5f)
            {
                landed = true;
                float weight = Mathf.InverseLerp(3.5f, 16f, fallSpeed);
                Sfx.Play(fallSpeed > 12 ? "land_hard" : "land_soft", gain: Mathf.Lerp(.1f, .22f, weight));
                if (fallSpeed > 17) Sfx.Play("recover", gain: .05f, delay: .18f);
                stride = strideRise = 0;
                stepped = false;
            }
            fallSpeed = 0;
        }
        grounded = motor.IsGrounded;
        // A capsule can lose contact for a couple of ticks between adjacent risers.
        // Preserve the stride through that gap, using the motor's existing grace period.
        bool crossingRiser = moving && (stairs || stepped) && motor.HasWalkingSupport;
        bool resting = rest && rest.IsResting;
        restBlend = Mathf.MoveTowards(restBlend, resting ? 1 : 0, Time.fixedDeltaTime * .4f);
        bool walk = !resting && distance > .4f * Time.fixedDeltaTime && (grounded || wet || crossingRiser);
        if (walk)
        {
            if (!moving)
            {
                walkDistance = strideRise = 0;
                stepped = false;
                // Landing is the first footfall. A new starting scuff would double it.
                stride = landed ? 0 : .83f;
                if (!wet && !landed) Sfx.Play("start", gain: .05f, gap: 1.4f);
            }
            else if (Vector3.Dot(direction, delta.normalized) < .55f)
            {
                if (walkDistance > 1.25f)
                    Sfx.Play(wet ? "water_turn" : "turn", gain: .08f, gap: 1.4f);
                strideRise = 0;
            }
            direction = delta.normalized;
            walkDistance += distance;
            stride += distance;
            strideRise += rise;
            stepped |= Mathf.Abs(motor.StepDelta) > .07f;

            // Upper flights use a smooth ramp. Lower flights have separate risers.
            // One cadence for both keeps stair cues from stacking on normal footsteps.
            bool climbing = !wet && Mathf.Abs(strideRise) > .065f && (stairs || stepped);
            float stepLength = wet ? 1.48f : climbing ? 1.16f : 1.75f;
            if ((grounded || wet) && stride >= stepLength)
            {
                if (!wet) SampleGround(foot);
                if (wet) Sfx.Play(depth > .55f ? "water_deep" : "water_step", gain: .125f);
                else if ((stairs || stepped) && Mathf.Abs(strideRise) > .065f)
                    Sfx.Play(strideRise > 0 ? "stair_up" : "stair_down", gain: .16f, gap: .21f);
                else PlayStep();
                otherFoot = !otherFoot;
                stride = strideRise = 0;
                stepped = false;
                if (hands && hands.IsHoldingDuck) Sfx.Play("carry_shift", gain: .065f, gap: 3.8f);
            }
            StepPhase = (otherFoot ? 1f : 0f) + Mathf.Clamp01(stride / stepLength);
            if (grounded) WalkSpeed = distance / Time.fixedDeltaTime;
        }
        else if (!resting && moving && grounded && walkDistance > 2.6f)
            Sfx.Play(wet ? "water_stop" : "brake", gain: .07f, gap: 1.2f);
        moving = walk;
        if (Time.time >= nextZone)
        {
            nextZone = Time.time + .22f;
            Environment(foot, InCave);
        }
    }

    void PlayStep()
    {
        float moisture = Mathf.Clamp01((wetUntil - Time.time) / 2f);
        bool wetTile = ground == "tile" && moisture > .6f;
        // Sand and grass recordings carry more energy than short marble and deck taps.
        float gain = ground switch
        {
            "sand" => .13f,
            "grass" or "path" => .145f,
            "marble" or "deck" => .19f,
            _ => .16f
        };
        Sfx.Play(wetTile ? "step_wet" : "step_" + ground, gain: gain);
        if (!wetTile && hands && hands.HeldDuck && hands.HeldDuck.BackwardOnly)
            Sfx.Play("shoe_glide", gain: .14f, gap: .32f);
        if (moisture > 0 && !wetTile && ground != "damp")
        {
            bool porous = ground == "grass" || ground == "path" || ground == "sand";
            Sfx.Play("wet_layer", gain: moisture * (porous ? .02f : .055f));
        }
    }

    void OnCollisionEnter(Collision other)
    {
        if (other.contactCount > 0 && Mathf.Abs(other.GetContact(0).normal.y) < .3f &&
            other.relativeVelocity.sqrMagnitude > 10) Sfx.Play("wall_stop", gain: .1f, gap: 1.2f);
    }

    void SampleGround(Vector3 foot)
    {
        ground = "marble";
        stairs = false;
        grottoFloor = foot.y < -1.6f;
        if (grottoFloor) ground = Vector3.Distance(foot, Pond) < 13 ? "damp" : "shale";
        else if (Physics.Raycast(foot + Vector3.up * .22f, Vector3.down, out var hit, .63f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            grottoFloor = hit.collider.name.StartsWith("Gallery ");
            stairs = SurfaceAudio.Stairs(hit);
            ground = grottoFloor ? "shale" :
                finishes.At(hit.point, stairs ? .2f : .11f) ?? SurfaceAudio.Ground(hit);
        }
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)weather.NextDouble());

    void Bed(string id, float level) =>
        Sfx.Loop(id, transform, level * (1 + .2f * restBlend), local: true, ambient: true, syncToWorld: true);

    void Shore(Vector3 foot, float nearestPool, float outdoors)
    {
        var waterline = foot;
        float closest = float.PositiveInfinity;
        if (coast != null)
            foreach (var point in coast)
            {
                float distance = (point - foot).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                waterline = point;
            }

        // Retain elevation as a fallback for island scenes missing their boundary.
        float surf = float.IsInfinity(closest)
            ? Mathf.InverseLerp(1.45f, -.45f, foot.y)
            : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(32, 3, Mathf.Sqrt(closest)));
        surf *= outdoors * Mathf.InverseLerp(2, 8, nearestPool);
        float swell = Mathf.PerlinNoise(5.39f, Time.time * .075f);
        Bed("amb_surf", surf * Mathf.Lerp(.27f, .54f, swell));
        if (Time.time < nextWave) return;
        nextWave = Time.time + Range(7, 15);
        if (surf > .62f)
            Sfx.Play("edge_wave", waterline, surf * Range(.14f, .23f), ambient: true, minDistance: 7f);
    }

    void Birds(Vector3 foot, float hour, bool sheltered)
    {
        if (Time.time < nextBird) return;
        // Schedule even when sheltered so exiting a building never triggers a call.
        bool morning = hour < 10f;
        nextBird = Time.time + (morning ? Range(18, 41) : Range(32, 66));
        if (sheltered || hour < 5.5f || hour > 18.3f) return;
        float angle = Range(0, Mathf.PI * 2);
        var perch = foot + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Range(10, 17);
        perch.y += Range(4, 8);
        Sfx.Play("amb_blackbird", perch, Range(.20f, .29f), ambient: true, minDistance: 6f);
    }

    void Environment(Vector3 foot, bool cave)
    {
        if (cave)
        {
            Bed("amb_cave", .44f);
            Bed("amb_falls", .4f * Mathf.InverseLerp(24, 3, Vector3.Distance(foot, Falls)));
            Bed("amb_pond", .4f * Mathf.InverseLerp(16, 6, Vector3.Distance(foot, Pond)));
            if (Time.time >= nextDrip)
            {
                nextDrip = Time.time + Range(6, 18);
                var position = foot + new Vector3(Range(-4f, 4f), 3, Range(-4f, 4f));
                Sfx.Play("amb_drip", position, .26f, ambient: true);
            }
            if (nextBird < Time.time) nextBird = Time.time + Range(6, 19);
            return;
        }
        float nearest = 100;
        foreach (var pool in pools)
            if (pool && pool.surface) nearest = Mathf.Min(nearest, Mathf.Sqrt(pool.surface.bounds.SqrDistance(foot)));
        Bed("amb_pool", .39f * Mathf.InverseLerp(8, 1, nearest));
        bool inside = Physics.Raycast(foot + Vector3.up * 1.6f, Vector3.up, 3.8f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float outdoors = inside ? .22f : 1;
        Bed("amb_villa", inside ? .36f : 0);
        float hour = day ? day.hour : 12;
        float night = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(5.7f, 7.5f, Mathf.Abs(hour - 12.25f)));
        float breeze = Mathf.Lerp(.17f, .36f, Mathf.PerlinNoise(Time.time * .085f, 3.1f));
        Bed("amb_breeze", outdoors * breeze * (1 - .4f * night));
        Bed("amb_night", outdoors * .45f * night);
        if (ground == "grass" && meadow && meadow.isActiveAndEnabled && meadow.speed > 0)
        {
            float strength = Mathf.Sqrt(Mathf.Clamp(meadow.wind, 0, 2));
            float gust = Mathf.PerlinNoise(11.2f, Time.time * meadow.speed * .1f / Mathf.Max(.2f, meadow.waveSize));
            Bed("amb_green", (.16f + .24f * gust * meadow.gustStrength) * strength * outdoors);
        }
        Shore(foot, nearest, outdoors);
        Birds(foot, hour, inside);
    }
}
