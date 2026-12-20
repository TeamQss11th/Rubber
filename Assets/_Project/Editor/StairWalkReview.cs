using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Rubber.Gameplay.Player;

namespace Rubber.EditorTools
{
    [InitializeOnLoad]
    static class StairWalkReview
    {
        const string Key = "Finduck.StairWalk";
        const string Report = "Library/StairWalk.txt";
        static StairWalkReview()
        {
            EditorApplication.update += Run;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                var previous = Physics.simulationMode;
                using var log = new StreamWriter(Report);
                try
                {
                    Physics.simulationMode = SimulationMode.Script;
                    Walk(log);
                }
                catch (System.Exception error) { log.WriteLine(error); }
                finally
                {
                    Physics.simulationMode = previous;
                    EditorApplication.ExitPlaymode();
                }
            };
        }

        static void Run()
        {
            const string request = "Library/AlignRoofWalk.request";
            if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().name != "Finduck Environment Review") return;
            File.Delete(request);
            FinduckRoofAlignment.Apply();
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        static void Walk(StreamWriter log)
        {
            var player = SceneManager.GetActiveScene().GetRootGameObjects().Single(g => g.name == "Beach Villa - Walkthrough");
            player.SetActive(true);
            var motor = player.GetComponentInChildren<PlayerMovement>();
            var body = motor.GetComponent<Rigidbody>();
            var capsule = motor.GetComponent<CapsuleCollider>();
            var view = (Transform)new SerializedObject(motor).FindProperty("view").objectReferenceValue;
            var forward = Vector3.ProjectOnPlane(view ? view.forward : motor.transform.forward,Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up,forward);
            body.position = new Vector3(-6.85f,2.46f,21);
            body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            void Tick(Vector3 delta)
            {
                motor.Move(new Vector2(Vector3.Dot(delta,right),Vector3.Dot(delta,forward)));
                motor.SendMessage("FixedUpdate");
                Physics.Simulate(Time.fixedDeltaTime);
            }
            for(int i=0;i<20;i++) Tick(Vector3.zero);
            log.WriteLine($"Start {body.position} height={capsule.height} radius={capsule.radius}");
            foreach(var c in Physics.OverlapBox(new Vector3(-5,7.9f,18),new Vector3(.9f,.4f,1.9f)))
                log.WriteLine($"{c.name} {c.bounds}");
            void Go(float x,float z,float floor)
            {
                for(int i=0;i<220;i++)
                {
                    var delta = new Vector3(x-body.position.x,0,z-body.position.z);
                    if(delta.magnitude < .1f) break;
                    Tick(delta.normalized);
                }
                for(int i=0;i<12;i++) Tick(Vector3.zero);
                var end = body.position;
                log.WriteLine($"goal {x},{z} floor {floor} reached {end}");
                if (Mathf.Abs(end.y-floor)>.2f || Vector2.Distance(new Vector2(end.x,end.z),new Vector2(x,z))>.25f)
                {
                    foreach(var c in Physics.OverlapSphere(end+Vector3.up*.8f,1.3f)) log.WriteLine($"near {c.name} {c.bounds}");
                    throw new System.Exception("BLOCK");
                }
            }
            Go(-6.85f,15.35f,5.2f);
            Go(-5f,15.35f,5.2f);
            Go(-5f,21,7.99f);
            Go(-7f,21,7.99f);
            Go(-7f,15,10.78f);
            Go(-7f,21,7.99f);
            Go(-5f,21,7.99f);
            Go(-5f,15.35f,5.2f);
            Go(-6.85f,15.35f,5.2f);
            Go(-6.85f,21,2.4f);
            log.WriteLine("PASS");
        }
    }
}
