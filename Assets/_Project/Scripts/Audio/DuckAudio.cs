using Rubber.Gameplay.Ducks;
using Rubber.World;
using UnityEngine;

// Observe buoyancy before VillaDuckReturn can pause the last physics tick.
[DefaultExecutionOrder(90)]
public sealed class DuckAudio : MonoBehaviour
{
    RubberDuckInteractable duck;
    VillaDuckBuoyancy buoyancy;
    Rigidbody body;
    float contactUntil, groundUntil, lastHit, lastDownSpeed, wetUntil, birth, nextWake;
    float enteredAt = float.NegativeInfinity;
    float pendingSpeed;
    string pendingCue, lastCue;
    Vector3 pendingPoint;
    bool bobbed;
    bool wet, settled, sliding, moving, stuck, jet, airborne, bright, initialized;
    int id;

    void Start()
    {
        duck = GetComponent<RubberDuckInteractable>();
        body = GetComponent<Rigidbody>();
        buoyancy = GetComponent<VillaDuckBuoyancy>();
        id = duck.Data ? duck.Data.Id : 0;
        birth = Time.time;
        stuck = body.isKinematic;
    }

    void OnCollisionStay(Collision other) => TrackContact(other);

    void TrackContact(Collision other)
    {
        contactUntil = Time.time + .075f;
        if (other.contactCount > 0 && other.GetContact(0).normal.y > .5f)
            groundUntil = contactUntil;
    }

    void OnCollisionEnter(Collision other)
    {
        TrackContact(other);
        if (!duck || duck.IsHeld || Time.time - birth < .55f || !Sfx.Near(transform.position)) return;
        float impact = other.relativeVelocity.magnitude;
        if (impact < .85f || impact <= pendingSpeed) return;

        // Physics callbacks precede the next buoyancy sample. Keep the strongest
        // contact until we know if the hull also crossed the water this tick.
        pendingPoint = other.contactCount > 0 ? other.GetContact(0).point : body.position;
        pendingCue = Impact(other, pendingPoint);
        pendingSpeed = impact;
    }

    void ResolveContact(bool inWater)
    {
        if (pendingSpeed == 0) return;
        float impact = pendingSpeed;
        pendingSpeed = 0;
        if (inWater || duck.IsHeld || Time.time - lastHit < .095f) return;
        bool repeat = lastCue == pendingCue && Time.time - lastHit < .48f;
        bool soft = pendingCue == "hit_grass" || pendingCue == "hit_sand" || pendingCue == "hit_cloth";
        if (repeat && soft) return;
        float gain = Mathf.Clamp(impact * .1f, .23f, .73f);
        Sfx.Play(repeat ? "rebound" : pendingCue, pendingPoint, repeat ? gain * .55f : gain);
        lastHit = Time.time;
        lastCue = pendingCue;
        moving = !soft;
    }

    static string Impact(Collision hit, Vector3 at)
    {
        if (hit.collider.GetComponentInParent<RubberDuckInteractable>()) return "hit_pair";
        int tri = -1;
        if (hit.collider is MeshCollider && hit.contactCount > 0)
        {
            var n = hit.GetContact(0).normal;
            if (hit.collider.Raycast(new Ray(at + .08f * n, -n), out var probe, .2f)) tri = probe.triangleIndex;
        }
        string m = SurfaceAudio.Material(hit.collider, tri);
        if (m.Contains("glass") || m.Contains("window")) return "hit_glass";
        if (m.Contains("linen") || m.Contains("curtain") || m.Contains("cushion") || m.Contains("sofa")) return "hit_cloth";
        if (m.Contains("metal") || m.Contains("grill") || m.Contains("steel") || m.Contains("rail")) return "hit_metal";
        if (m.Contains("teak") || m.Contains("wood") || m.Contains("deck")) return "hit_wood";
        if (m.Contains("sand")) return "hit_sand";
        if (m.Contains("meadow") || m.Contains("grass")) return "hit_grass";
        if (m.Contains("rock") || m.Contains("lime") || at.y < -1.6f) return "hit_rock";
        return "hit_stone";
    }

    void FixedUpdate()
    {
        var at = body.position;
        float speed = body.isKinematic ? 0 : body.linearVelocity.magnitude;
        bool touching = contactUntil > Time.time;
        bool floating = buoyancy && buoyancy.IsFloating;
        if (duck.IsHeld)
        {
            wetUntil = 0;
            enteredAt = float.NegativeInfinity;
            contactUntil = groundUntil = 0;
            lastHit = 0;
            lastCue = null;
        }
        if (floating) wetUntil = Time.time + .42f;
        bool inWater = !duck.IsHeld && (floating || wetUntil > Time.time);
        ResolveContact(inWater);
        if (floating && !wet && Time.time - enteredAt >= 1.5f)
        {
            enteredAt = Time.time;
            bobbed = false;
            float plunge = Mathf.Max(lastDownSpeed, -body.linearVelocity.y);
            var surface = new Vector3(at.x, buoyancy.water.Height, at.z);
            Sfx.Play(plunge > 5 ? "duck_in_high" : "duck_in_low", surface,
                Mathf.Lerp(.54f, .77f, Mathf.InverseLerp(1, 10, plunge)), minDistance: 4f);
            if (id == 2015) Sfx.Play("dive_bubbles", at);
            nextWake = Time.time + .8f;
            moving = false;
        }
        if (inWater && !bobbed && body.linearVelocity.y > 1 && Time.time - enteredAt > .27f)
        {
            Sfx.Play("duck_bob", at, .2f, .85f);
            bobbed = true;
        }
        if (inWater && Time.time > nextWake && speed > .3f && Sfx.Near(at, 5))
        {
            Sfx.Play("duck_wake", at, .25f, 1.4f);
            nextWake = Time.time + 2.2f + .13f * (id % 7);
        }
        wet = inWater;
        bool stable = floating && buoyancy.IsSettled;
        if (stable && !settled) Sfx.Play("duck_settled", at, .36f, .9f);
        settled = stable;
        bool flying = !inWater && !touching && duck.IsThrown && speed > 4;
        if (flying)
        {
            Sfx.Loop("flight", transform, Mathf.Min(speed * .04f, .51f));
            if (!airborne && speed > 9 && Sfx.Near(at, 4)) Sfx.Play("flyby", at, .43f);
        }
        airborne = flying;
        bool rolling = !wet && !duck.IsHeld && groundUntil > Time.time && speed > .56f;
        if (rolling) Sfx.Loop(id == 2021 ? "ice_slide" : "roll", transform, Mathf.Min(.38f, speed * .12f));
        if (!rolling && sliding) Sfx.Play("ice_stop", at, .4f, .4f);
        sliding = rolling && id == 2021;
        if (moving && (duck.IsHeld || speed < .12f || body.isKinematic))
        {
            if (touching && !duck.IsHeld && !body.isKinematic) Sfx.Play("settle_ground", at, .32f);
            moving = false;
        }
        Special(at, speed, touching);
        lastDownSpeed = body.isKinematic ? 0 : Mathf.Max(0, -body.linearVelocity.y);
        initialized = true;
    }

    void Special(Vector3 at, float speed, bool touching)
    {
        switch (id)
        {
            case 2014:
                if (!duck.IsHeld && !wet && !touching && speed > .45f) Sfx.Loop("balloon_drift", transform, .3f);
                break;
            case 2017:
                if (Sfx.Near(at, 2.8f)) Sfx.Loop("hero_aura", transform, .17f);
                break;
            case 2018:
                if (Sfx.Near(at, 4)) Sfx.Loop("steam", transform, .25f);
                break;
            case 2019:
                bool attached = !duck.IsHeld && body.isKinematic;
                if (attached && !stuck) Sfx.Play("wall_stick", at);
                stuck = attached;
                break;
            case 2020:
                bool thrust = duck.IsHovering && !duck.IsHeld && Time.time >= duck.HoverResumeTime;
                if (thrust != jet && initialized) Sfx.Play(thrust ? "jet_start" : "jet_off", at);
                if (thrust) Sfx.Loop("jet_loop", transform, .34f);
                jet = thrust;
                break;
            case 2022:
                float darkness = Mathf.Max(at.y < -1.6f ? 1 : 0, Shader.GetGlobalFloat("_IslandNight"));
                bool glow = darkness > (bright ? .35f : .65f);
                if (initialized && glow != bright && Sfx.Near(at, 4)) Sfx.Play("glow_shift", at, .38f, 2);
                bright = glow;
                break;
        }
    }
}
