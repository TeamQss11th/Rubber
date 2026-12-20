using System;
using System.Collections.Generic;
using UnityEngine;

public enum EnvironmentZone { DuckMonument, NorthGarden, Resort, PicnicGarden, EastGarden, OceanTerrace, Beach }
public enum EnvironmentPhase { LargeNature, SmallNature, Furniture, Decoration }

[CreateAssetMenu(menuName = "Finduck/Environment Plan")]
public sealed class FinduckEnvironmentPlan : ScriptableObject
{
    [Serializable] public sealed class Placement
    {
        public EnvironmentZone zone;
        public EnvironmentPhase phase;
        public GameObject prefab;
        public Vector3 position;
        public float rotation;
        [Min(.1f)] public float scale = 1;
        [Min(0)] public float clearance = .5f;
    }
    public List<Placement> placements = new List<Placement>();
}
