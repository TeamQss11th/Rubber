using UnityEngine;
using UnityEngine.Events;
using Rubber.Gameplay.Ducks;

namespace Rubber.World
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VillaDuckBuoyancy : MonoBehaviour
    {
        public VillaPoolWater water;
        public Vector3[] floatPoints;
        public float equilibriumDepth=.045f;
        public float waterResistance=3;
        public UnityEvent onSettled=new UnityEvent();
        public bool IsFloating{get;private set;}
        public bool IsSettled{get;private set;}
        Rigidbody body;float stableTime;bool notified;
        RubberDuckInteractable duck;
        BoxCollider hull;
        void Awake()
        {
            body=GetComponent<Rigidbody>();
            duck=GetComponent<RubberDuckInteractable>();
            hull=GetComponent<BoxCollider>();
        }
        void FixedUpdate()
        {
            IsFloating=false;
            if(body.isKinematic || (duck && (duck.IsHeld || duck.IsHovering))){ResetState();return;}
            var currentPool=VillaPoolWater.FindAt(body.worldCenterOfMass);
            if(currentPool&&currentPool!=water){water=currentPool;ResetState();}
            if(!water||!water.isActiveAndEnabled){ResetState();return;}
            if (duck && hull && water.surface)
            {
                var bounds=hull.bounds;
                if(bounds.min.y>=water.Height || bounds.max.y<water.bottom){ResetState();return;}
                IsFloating=TestPoolBuoyancy.Apply(body,duck,hull,water.surface.bounds,null,water);
                if(IsFloating) duck.EndThrow();
            }
            else IsFloating=ApplyFloatPoints();
            if(!IsFloating){ResetState();return;}
            bool poseValid=(duck && duck.Data && !duck.Data.UseUprightStabilization)
                || Vector3.Dot(transform.up,Vector3.up)>.85f;
            bool stable=poseValid && water.Contains(body.worldCenterOfMass)
                && body.linearVelocity.sqrMagnitude<.01f && body.angularVelocity.sqrMagnitude<.04f;
            stableTime=stable?stableTime+Time.fixedDeltaTime:0;IsSettled=stableTime>1;
            if(IsSettled&&!notified){notified=true;onSettled.Invoke();}
        }
        bool ApplyFloatPoints()
        {
            if(floatPoints==null||floatPoints.Length==0)return false;
            int submerged=0;
            foreach(var local in floatPoints)
            {
                var p=transform.TransformPoint(local);float depth=water.Height-p.y;
                if(depth<=0||p.y<water.bottom||!water.Contains(p))continue;
                submerged++;
                float ratio=Mathf.Clamp(depth/Mathf.Max(.005f,equilibriumDepth),0,4);
                float lift=body.mass*Physics.gravity.magnitude/floatPoints.Length*(duck?duck.LimitBuoyancy(ratio):ratio);
                var resistance=-body.GetPointVelocity(p)*body.mass*waterResistance/floatPoints.Length;
                body.AddForceAtPosition(Vector3.up*lift+resistance,p,ForceMode.Force);
            }
            return submerged>0;
        }
        public void ResetState(){stableTime=0;notified=false;IsFloating=IsSettled=false;}
    }
}
