using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    // Filled in by muted_unity.py and run in a copy of the project: never part of the project itself.
    // A photo session (the body) finds here: player, cam (the player's view), side (a free camera),
    // prefab (the Duelist), roster, Out (the folder for pictures) and the helpers below.
    // Lines logged as "ZZ ..." are printed when it is done.
    public class ZzCaptureTests
    {
        private const string Out = "OUT_FOLDER";
        private const string Arena = "Assets/_Project/Scenes/M0_Arena.unity";

        [UnityTest]
        public IEnumerator Capture()
        {
            int savedShield = DuelSettings.PlayerShield, savedWeapon = DuelSettings.PlayerWeapon, savedLook = DuelSettings.PlayerLook;
            DuelSettings.PlayerShield = 0;
            DuelSettings.PlayerWeapon = 0;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return new WaitForSeconds(0.5f);
            var input = Object.FindAnyObjectByType<PlayerCombatInput>();
            input.enabled = false;
            var player = input.GetComponent<MeleeCombatant>();
            Camera cam = Camera.main;
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Duelist.prefab");
            var roster = UnityEditor.AssetDatabase.LoadAssetAtPath<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            var side = new GameObject("SideCam").AddComponent<Camera>();
            side.nearClipPlane = 0.02f;
            foreach (var other in Object.FindObjectsByType<MeleeCombatant>())
            {
                other.gameObject.SetActive(other == player);
            }

            Time.captureFramerate = 60; // the same frames every time, however slow the machine
//BODY
            Time.captureFramerate = 0;
            DuelSettings.PlayerShield = savedShield;
            DuelSettings.PlayerWeapon = savedWeapon;
            DuelSettings.PlayerLook = savedLook;
        }

        private static T A<T>(string name) where T : Object =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/Data/Weapons/" + name + ".asset");

        /// <summary>A soldier who only does what he is told, standing in the open beside the arena.</summary>
        private static MeleeCombatant Stand(GameObject prefab, SoldierRoster roster, int look, Vector3 at)
        {
            var go = Object.Instantiate(prefab, at, Quaternion.Euler(0f, 180f, 0f));
            go.GetComponent<DuelistBrain>().enabled = false;
            foreach (var part in go.GetComponents<MonoBehaviour>())
            {
                part.enabled &= !part.GetType().Name.Contains("Motor"); // no ground out there
            }

            roster.Dress(go.GetComponent<SoldierBody>(), look);
            var fighter = go.GetComponent<MeleeCombatant>();
            fighter.SwayScale = 0f;
            return fighter;
        }

        private static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        /// <summary>Waits until an attack is this far (0-1 windup, 1-2 strike, 2-3 recovery), or over.</summary>
        private static IEnumerator Until(MeleeCombatant f, float progress)
        {
            while (f.IsAttacking && f.AttackProgress < progress)
            {
                yield return null;
            }

            yield return null;
        }

        /// <summary>Aims a camera at a point from a direction given in the fighter's own terms (degrees round him, 0 = his front).</summary>
        private static void Aim(Camera c, Transform fighter, Vector3 at, float yaw, float height, float distance, float fov)
        {
            c.fieldOfView = fov;
            c.transform.position = at + (Quaternion.Euler(0f, yaw, 0f) * fighter.forward + Vector3.up * height).normalized * distance;
            c.transform.LookAt(at);
        }

        /// <summary>One picture made of many: rows by columns.</summary>
        private sealed class Sheet
        {
            private readonly int _w, _h, _rows;
            private readonly RenderTexture _target;
            private readonly Texture2D _all;

            public Sheet(int columns, int rows, int w, int h)
            {
                (_w, _h, _rows) = (w, h, rows);
                _target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                _all = new Texture2D(w * columns, h * rows, TextureFormat.RGB24, false);
            }

            public void Take(Camera c, int column, int row)
            {
                c.targetTexture = _target;
                c.Render();
                RenderTexture.active = _target;
                _all.ReadPixels(new Rect(0, 0, _w, _h), column * _w, (_rows - 1 - row) * _h);
                RenderTexture.active = null;
                c.targetTexture = null;
            }

            public void Save(string file)
            {
                _all.Apply();
                File.WriteAllBytes(Out + file + ".png", _all.EncodeToPNG());
            }
        }
    }
}
