using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LumiWorld.Tests.Editor
{
    [InitializeOnLoad]
    public static class Island3SceneProbe
    {
        private const string State = "LumiWorld.Island3.SceneProbe";
        private static IEnumerator phase;
        private static object pending;
        private static double deadline;

        static Island3SceneProbe()
        {
            if (!SessionState.GetBool(State, false)) return;
            EditorApplication.playModeStateChanged += Changed;
        }

        public static void Start()
        {
            if (PlayerSettings.productName != "Island3QA" || PlayerSettings.companyName != "LumiWorldQA")
            {
                EditorApplication.Exit(3);
                return;
            }
            SessionState.SetBool(State, true);
            EditorApplication.playModeStateChanged -= Changed;
            EditorApplication.playModeStateChanged += Changed;
            EditorSceneManager.OpenScene("Assets/Scenes/MapBuilding.unity");
            EditorApplication.isPlaying = true;
        }

        private static void Changed(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                phase = Island3EnvironmentTests.RunSceneChecks();
                deadline = EditorApplication.timeSinceStartup + 90;
                EditorApplication.update += Step;
            }
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(State, false))
            {
                SessionState.SetBool(State, false);
                EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetInt(State + ".code", 1));
            }
        }

        private static void Step()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("QA play scene exceeded 90 seconds.");
                if (pending is CustomYieldInstruction custom && custom.keepWaiting) return;
                if (pending is AsyncOperation request && !request.isDone) return;
                if (phase.MoveNext())
                {
                    pending = phase.Current;
                    return;
                }
                Finish("PASS", 0);
            }
            catch (Exception e) { Finish(e.ToString(), 1); }
        }

        private static void Finish(string result, int code)
        {
            var path = Environment.GetEnvironmentVariable("LUMIWORLD_ISLAND3_EVIDENCE");
            File.WriteAllText(Path.Combine(path, "scene-probe.txt"), result);
            Debug.Log(result);
            EditorApplication.update -= Step;
            SessionState.SetInt(State + ".code", code);
            EditorApplication.isPlaying = false;
        }
    }
}
