using System.Collections.Generic;
using UnityEngine;
using FantasyKingdom.Health;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    [DefaultExecutionOrder(200)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        static CombatFeedback instance;
        struct Frozen { public Animator animator; public float speed; }
        readonly List<Frozen> frozen = new List<Frozen>();
        struct Popup { public Vector3 position; public int damage; public float born, drift; public bool player, blocked; }
        readonly List<Popup> popups = new List<Popup>();
        float stoppedUntil, shakeUntil;
        Camera shakenCamera;
        Vector3 cameraOffset;
        GUIStyle style;
        static readonly Vector2[] OutlineOffsets = { new Vector2(-2, 0), new Vector2(2, 0), new Vector2(0, -2), new Vector2(0, 2) };
        public static bool IsStopped => instance && Time.unscaledTime < instance.stoppedUntil;
        public static CombatFeedback Ensure()
        {
            if (!instance) instance = new GameObject("Combat Feedback").AddComponent<CombatFeedback>();
            return instance;
        }
        void Awake() { instance = this; }
        public void Block(Transform source, Transform target)
        {
            if (!target) return;
            if (popups.Count >= 48) popups.RemoveAt(0);
            popups.Add(new Popup { position = target.position + Vector3.up * 2.2f, born = Time.unscaledTime, blocked = true });
            if (source) Freeze(source.GetComponentInChildren<Animator>());
            Freeze(target.GetComponentInChildren<Animator>());
            stoppedUntil = Mathf.Max(stoppedUntil, Time.unscaledTime + .025f);
            shakeUntil = Time.unscaledTime + .08f;
        }
        public void Impact(Transform source, Transform target, int damage)
        {
            if (!target || damage <= 0) return;
            if (popups.Count >= 48) popups.RemoveAt(0);
            var body = target.GetComponent<CharacterController>();
            Vector3 anchor = body ? new Vector3(body.bounds.center.x, body.bounds.max.y + .2f, body.bounds.center.z)
                : target.position + Vector3.up * 2f;
            popups.Add(new Popup { position = anchor, damage = damage, born = Time.unscaledTime,
                drift = (popups.Count % 3 - 1) * 32f, player = target.GetComponent<PlayerHealth>() });
            // Pause only actors. Global time scale remains owned by the game's menus.
            if (source) Freeze(source.GetComponentInChildren<Animator>());
            Freeze(target.GetComponentInChildren<Animator>());
            stoppedUntil = Mathf.Max(stoppedUntil, Time.unscaledTime + .035f);
            shakeUntil = Time.unscaledTime + .12f;
        }
        void Freeze(Animator animator)
        {
            if (!animator || frozen.Exists(x => x.animator == animator)) return;
            frozen.Add(new Frozen { animator = animator, speed = animator.speed }); animator.speed = 0f;
        }
        void RestoreActors()
        {
            foreach (var actor in frozen)
            {
                if (!actor.animator) continue;
                var player = actor.animator.GetComponentInParent<PlayerHealth>();
                actor.animator.speed = player && player.IsDead ? 0f : actor.speed;
            }
            frozen.Clear();
        }
        void Update()
        {
            if (Time.unscaledTime >= stoppedUntil) RestoreActors();
            popups.RemoveAll(x => Time.unscaledTime - x.born > 1.05f);
        }
        void LateUpdate()
        {
            // ThirdPersonCamera reconstructs its pose every frame; do not subtract the old offset from that new pose.
            var camera = Camera.main;
            shakenCamera = null; cameraOffset = Vector3.zero;
            if (!camera || QuestJournal.IsAnyModalOpen || Time.unscaledTime >= shakeUntil) return;
            float fade = Mathf.Clamp01((shakeUntil - Time.unscaledTime) / .12f);
            cameraOffset = camera.transform.right * (Mathf.Sin(Time.unscaledTime * 130f) * .025f * fade);
            camera.transform.position += cameraOffset; shakenCamera = camera;
        }
        void OnDisable()
        {
            RestoreActors(); if (shakenCamera) shakenCamera.transform.position -= cameraOffset;
            if (instance == this) instance = null;
        }
        void OnGUI()
        {
            var camera = Camera.main;
            if (QuestJournal.IsAnyModalOpen || !camera) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                style.normal.textColor = Color.white;
            }
            var old = GUI.color;
            int oldDepth = GUI.depth;
            GUI.depth = -100;
            foreach (var popup in popups)
            {
                float age = Time.unscaledTime - popup.born;
                Vector3 point = camera.WorldToScreenPoint(popup.position);
                if (point.z <= 0f) continue;
                float scale = Mathf.Clamp(Screen.height / 900f, .8f, 1.65f);
                float rise = (1f - Mathf.Exp(-age * 3f)) * 72f * scale;
                float alpha = Mathf.Clamp01((1.05f - age) / .35f);
                style.fontSize = Mathf.RoundToInt(Mathf.Lerp(38f, 27f, Mathf.Clamp01(age / .16f)) * scale);
                var rect = new Rect(point.x - 90f + popup.drift * age * scale,
                    Screen.height - point.y - rise - 28f * scale, 180f, 56f * scale);
                string text = popup.blocked ? "BLOCK" : popup.damage.ToString();
                GUI.color = new Color(.08f, .035f, .015f, alpha);
                foreach (var offset in OutlineOffsets)
                    GUI.Label(new Rect(rect.position + offset * scale, rect.size), text, style);
                GUI.color = popup.blocked ? new Color(.45f, .85f, 1f, alpha)
                    : popup.player ? new Color(1f, .3f, .22f, alpha) : new Color(1f, .88f, .35f, alpha);
                GUI.Label(rect, text, style);
            }
            GUI.color = old;
            GUI.depth = oldDepth;
        }
    }
}
