using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using Rubber.UI;
using Rubber.Gameplay.Player;

namespace Rubber.EditorTools
{
    [InitializeOnLoad] public static class VillaMenuChecks
    {
        static VillaMenuChecks(){EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("VillaMenuChecks",false)){SessionState.SetBool("VillaMenuChecks",false);Rubber.Core.SceneManager.instance.StartCoroutine(Check());}};}
        public static void Run()
        {
            if(Application.isPlaying)throw new InvalidOperationException("Exit Play mode.");
            EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene(VillaFlowSetup.Menu);
            SessionState.SetBool("VillaMenuChecks",true);
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();EditorApplication.isPlaying=true;
        }
        static IEnumerator Wait(Func<bool> ready)
        {
            float until=Time.realtimeSinceStartup+90;
            while(!ready()){if(Time.realtimeSinceStartup>until)throw new TimeoutException("Menu check timed out.");yield return null;}
        }
        static IEnumerator Check()
        {
            Directory.CreateDirectory("Docs/MenuBackground");var lines=new List<string>();var errors=new List<string>();
            void Assert(bool condition,string label){lines.Add((condition?"PASS ":"FAIL ")+label);File.WriteAllLines("Docs/MenuBackground/checks.txt",lines);}
            Application.LogCallback log=(m,s,t)=>{if(t==LogType.Exception||t==LogType.Error)errors.Add(m);};Application.logMessageReceived+=log;
            bool background=Application.runInBackground;Application.runInBackground=true;
            try
            {
                yield return new WaitForEndOfFrame();
                var sunset=UnityEngine.Object.FindAnyObjectByType<MenuSunset>();
                var stage=GameObject.Find("MenuSunset(Clone)");
                Assert(sunset && stage && stage.TryGetComponent<MeshFilter>(out var water) &&
                    water.sharedMesh && water.sharedMesh.vertexCount>0,"sunset pool surface rendered");
                Assert(!LoadingScreenUI.IsLoading && SceneManager.sceneCount==1 &&
                       !UnityEngine.Object.FindAnyObjectByType<PlayerInputReader>(),"menu opens without loading a gameplay preview");
                Assert(UnityEngine.Object.FindObjectsByType<EventSystem>().Length==1&&Cursor.lockState==CursorLockMode.None,"one menu input system and free cursor");
                if(stage)
                {
                    var bar=UnityEngine.Object.FindAnyObjectByType<PoolMenuBar>();
                    yield return Wait(()=>!bar||!bar.IsIntroducing);
                    var duck=stage.transform.Find("Duck");
                    var position=duck.position;
                    float travel=0;
                    for(float end=Time.realtimeSinceStartup+1.5f;Time.realtimeSinceStartup<end;){
                        yield return null;
                        travel=Mathf.Max(travel,Vector3.Distance(position,duck.position));
                    }
                    Assert(travel>.002f,"duck follows the waves");
                }
                var menuUI=UnityEngine.Object.FindAnyObjectByType<MainMenuTransition>();
                var startButton=(UnityEngine.UI.Button)new SerializedObject(menuUI).FindProperty("startButton").objectReferenceValue;
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(null,startButton.transform.position)},hits);
                Assert(hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==startButton,"background does not block Start button");
                startButton.onClick.Invoke();
                yield return Wait(()=>!LoadingScreenUI.IsLoading&&SceneManager.GetActiveScene().name=="GameplayScene");
                yield return null;
                var flow=UnityEngine.Object.FindAnyObjectByType<Rubber.Core.VillaGameFlow>();
                Assert(flow&&flow.enabled&&flow.input.enabled&&flow.registry.ReturnedCount==0,"fresh gameplay after menu preview");
                Assert(SceneManager.sceneCount==1&&UnityEngine.Object.FindObjectsByType<EventSystem>().Length==1,"no duplicate villa or event system");
                flow.Pause();flow.ReturnToMenu();
                yield return Wait(()=>!LoadingScreenUI.IsLoading&&SceneManager.GetActiveScene().name=="MainMenu");
                Assert(UnityEngine.Object.FindObjectsByType<MenuSunset>().Length==1,"menu return restores one background");
                // A second menu/game round trip must also restore controls.
                UnityEngine.Object.FindAnyObjectByType<MainMenuTransition>().StartGame();
                yield return Wait(()=>!LoadingScreenUI.IsLoading&&SceneManager.GetActiveScene().name=="GameplayScene");
                yield return null;
                Assert(UnityEngine.Object.FindAnyObjectByType<Rubber.Core.VillaGameFlow>().input.enabled,"second start restores gameplay input");
                flow=UnityEngine.Object.FindAnyObjectByType<Rubber.Core.VillaGameFlow>();flow.Pause();flow.ReturnToMenu();
                yield return Wait(()=>UnityEngine.Object.FindAnyObjectByType<MainMenuTransition>());
                menuUI=UnityEngine.Object.FindAnyObjectByType<MainMenuTransition>();
                yield return null; // Register the original button listeners before clicking.
                menuUI.StartGame();
                yield return Wait(()=>!LoadingScreenUI.IsLoading);
                Assert(UnityEngine.Object.FindAnyObjectByType<MainMenuTransition>(),"Start during menu return does not start a competing transition");
                menuUI.StartGame();
                yield return Wait(()=>!LoadingScreenUI.IsLoading&&SceneManager.GetActiveScene().name=="GameplayScene");
                yield return null;
                Assert(SceneManager.sceneCount==1&&UnityEngine.Object.FindAnyObjectByType<Rubber.Core.VillaGameFlow>().input.enabled,"Start restores gameplay after the return transition");
                Assert(errors.Count==0,"runtime errors="+errors.Count);
            }
            finally
            {
                lines.AddRange(errors);File.WriteAllLines("Docs/MenuBackground/checks.txt",lines);
                Application.logMessageReceived-=log;Application.runInBackground=background;EditorApplication.isPlaying=false;
            }
        }
    }
}
