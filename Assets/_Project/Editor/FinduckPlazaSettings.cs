using System;
using System.Collections.Generic;
using UnityEngine;

public enum FinduckArea { RightPlaza }
public enum PlazaStage { Landmark, Facility, Prop, Plant, Detail }

public sealed class FinduckPlazaSettings : ScriptableObject
{
    public FinduckArea area;
    public Rect bounds = new Rect(30, 27, 22, 32);
    public Rect promenade = new Rect(36, 27, 3, 25);
    public Rect[] exclusions = Array.Empty<Rect>();
    [Range(0,1)] public float plantDensity = 1;
    [Min(0)] public float clearance = .35f;
    public int seed = 17;
    [Serializable] public class Placement
    {
        public GameObject prefab;
        public PlazaStage stage;
        public Vector2 position;
        public float yaw;
        public Vector2 scaleRange = Vector2.one;
        public Vector2 yawRange;
    }
    public List<Placement> placements = new List<Placement>();
}
