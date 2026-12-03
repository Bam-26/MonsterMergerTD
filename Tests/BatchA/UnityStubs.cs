using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;

// Minimal test doubles. These tests do not emulate Unity lifecycle or its JSON parser.
namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static void Destroy(Object o) { if (!ReferenceEquals(o, null)) o.Destroyed = true; }
        public static void DontDestroyOnLoad(Object o) { }
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object o) { return ReferenceEquals(this, o); }
        public override int GetHashCode() { return base.GetHashCode(); }
        protected void RequireAlive() { if (Destroyed) throw new InvalidOperationException("Destroyed test UI object"); }
    }
    public class GameObject : Object { public string name = "Test"; public bool activeSelf = true; public void SetActive(bool value) { RequireAlive(); activeSelf = value; } }
    public class Coroutine { }
    public class MonoBehaviour : Object
    {
        public GameObject gameObject = new GameObject();
        protected Coroutine StartCoroutine(IEnumerator routine) { return new Coroutine(); }
        protected void StopCoroutine(Coroutine routine) { }
    }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    public class SerializeField : Attribute { }
    public static class Application { public static string persistentDataPath; }
    public static class Time { public static int frameCount; public static float deltaTime = 0.02f; }
    public enum KeyCode { LeftControl, RightControl, LeftShift, RightShift, F1, F2, F3, F8, F9, B, N, C }
    public static class Input
    {
        public static readonly HashSet<KeyCode> Held = new HashSet<KeyCode>();
        public static readonly HashSet<KeyCode> Down = new HashSet<KeyCode>();
        public static bool GetKey(KeyCode key) { return Held.Contains(key); }
        public static bool GetKeyDown(KeyCode key) { return Down.Contains(key); }
    }
    public static class Debug
    {
        public static void Log(object s) { }
        public static void LogWarning(object s) { }
        public static void LogError(object s) { }
    }
    public static class Mathf
    {
        public static int Clamp(int n, int lo, int hi) { return Math.Max(lo, Math.Min(hi, n)); }
        public static int Min(int a, int b) { return Math.Min(a, b); }
    }
    public static class JsonUtility
    {
        public static string ToJson(object value, bool pretty)
        { return JsonConvert.SerializeObject(value, pretty ? Formatting.Indented : Formatting.None); }
        public static T FromJson<T>(string json)
        {
            var value = (T)FormatterServices.GetUninitializedObject(typeof(T));
            JsonConvert.PopulateObject(json, value);
            return value;
        }
    }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { public int buildIndex; }
    public static class SceneManager
    {
        public static Scene GetActiveScene() { return new Scene(); }
        public static void LoadScene(int index) { }
    }
}
namespace TMPro
{
    public class TextMeshProUGUI : UnityEngine.Object
    {
        private string value;
        public string text { get { RequireAlive(); return value; } set { RequireAlive(); this.value = value; } }
    }
}
namespace UnityEngine.UI
{
    public class Image : UnityEngine.Object { private object value; public object sprite { get { RequireAlive(); return value; } set { RequireAlive(); this.value = value; } } }
    public class Button : UnityEngine.Object { public bool interactable; }
}
public class AudioManager
{
    public static AudioManager Instance;
    public object upgradeTroopSFX;
    public void PlayButtonClick() { }
    public void PlaySFX(object clip) { }
    public float GetMasterVolume() { return 0.25f; }
    public float GetMusicVolume() { return 0.5f; }
    public float GetSFXVolume() { return 0.75f; }
}
public enum TroopRarity { Common, Rare, Epic, Legendary, Mythic, Boss }
public class TroopData { public string id = "Slime_Blue", displayName = "Slime"; public object icon; public TroopRarity rarity; }
public class TroopInstance
{
    public TroopData data;
    public int level, currentHealth = 20, currentAttack = 3;
    public float currentMoveSpeed = 1;
    public TroopInstance(TroopData d) { data = d; level = PersistenceManager.Instance.GetTroopLevel(d.id); }
    public int GetUpgradeCost() { return level >= 5 ? -1 : 1; }
    public void LevelUp() { level++; }
    public void ResetLevel() { level = 1; }
    public bool TryUpgradeWithGems() { return GemManager.Instance.SpendTotalGem(1); }
}
public class TroopSlot : UnityEngine.MonoBehaviour
{
    public object SlotSprite => null;
    public void Init(TroopData data, ShopManager shop) { shop.GetOrCreateInstance(data); }
    public void SetSelected(bool selected) { }
    public void Refresh() { }
}
