using UnityEngine;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Combat
{
    [DisallowMultipleComponent]
    public sealed class EnemyPresentation : MonoBehaviour
    {
        EnemyBrain brain;
        Renderer[] renderers;
        MaterialPropertyBlock[] original;
        MaterialPropertyBlock tint;
        LineRenderer warning;
        Material warningMaterial;
        GUIStyle label;
        float flashUntil;
        float shieldFeedbackUntil;
        bool shieldBroken;
        bool tinted;
        void Awake()
        {
            brain = GetComponent<EnemyBrain>();
            renderers = GetComponentsInChildren<Renderer>();
            original = new MaterialPropertyBlock[renderers.Length];
            for (int i = 0; i < original.Length; i++) { original[i] = new MaterialPropertyBlock(); renderers[i].GetPropertyBlock(original[i]); }
            tint = new MaterialPropertyBlock();
            var go = new GameObject("Attack Telegraph"); go.transform.SetParent(transform, false);
            warning = go.AddComponent<LineRenderer>(); warning.useWorldSpace = true;
            warning.widthMultiplier = .045f; warning.positionCount = 26; warning.enabled = false;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader)
            {
                warningMaterial = new Material(shader);
                warningMaterial.SetColor("_BaseColor", new Color(1f, .14f, .03f)); warningMaterial.color = new Color(1f, .14f, .03f);
                warning.sharedMaterial = warningMaterial;
            }
        }
        public void Flash() { flashUntil = Time.time + .08f; }
        public void ShieldImpact(bool broken)
        {
            shieldBroken = broken; shieldFeedbackUntil = Time.time + (broken ? 1.2f : .6f);
        }
        void LateUpdate()
        {
            if (!brain || !brain.definition) return;
            bool telegraph = brain.State == EnemyState.Windup && !brain.IsDead;
            warning.enabled = telegraph && !QuestJournal.IsAnyModalOpen;
            if (telegraph)
            {
                var attack = brain.definition.attackList[0];
                Vector3 center = transform.position + Vector3.up * .08f;
                warning.SetPosition(0, center);
                for (int i = 0; i < 24; i++)
                {
                    float angle = Mathf.Lerp(-attack.angle * .5f, attack.angle * .5f, i / 23f);
                    warning.SetPosition(i + 1, center + Quaternion.Euler(0f, angle, 0f) * transform.forward * attack.range);
                }
                warning.SetPosition(25, center);
            }
            bool white = Time.time < flashUntil;
            bool red = telegraph && brain.StateTime < .15f;
            if (white || red)
            {
                Color color = white ? Color.white * 2f : new Color(1.8f, .18f, .06f);
                tint.SetColor("_BaseColor", color); tint.SetColor("_Color", color);
                foreach (var renderer in renderers) if (renderer) renderer.SetPropertyBlock(tint);
                tinted = true;
            }
            else RestoreTint();
        }
        void RestoreTint()
        {
            if (!tinted) return;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i]) renderers[i].SetPropertyBlock(original[i]);
            tinted = false;
        }
        void OnDestroy() { if (warningMaterial) Destroy(warningMaterial); }
        void OnDisable() { RestoreTint(); if (warning) warning.enabled = false; }
        void OnGUI()
        {
            if (!brain || !brain.Health || brain.IsDead || !Camera.main || QuestJournal.IsAnyModalOpen) return;
            bool healthVisible = Time.time <= brain.Health.VisibleUntil;
            bool alert = brain.State == EnemyState.Alert;
            bool windup = brain.State == EnemyState.Windup;
            bool guarding = brain.State == EnemyState.Guard;
            bool shieldFeedback = Time.time < shieldFeedbackUntil;
            if (!healthVisible && !alert && !windup && !guarding && !shieldFeedback && !brain.showState) return;
            if (Vector3.Distance(Camera.main.transform.position, transform.position) > 30f) return;
            Vector3 point = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 3f);
            if (point.z <= 0f) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float x = point.x - 70f, y = Screen.height - point.y;
            Color old = GUI.color;
            GUI.color = new Color(1f, .9f, .72f);
            string title = shieldFeedback ? (shieldBroken ? "破防！" : "格挡 · 减伤 " + Mathf.RoundToInt((1f - brain.definition.guardedDamageMultiplier) * 100f) + "%")
                : guarding ? "举盾防御 · 绕后或下劈" : windup ? "即将挥砍 · 躲开！" : brain.definition.displayName;
            GUI.Label(new Rect(x - 45, y - 27, 230, 24), title, label);
            GUI.color = new Color(.08f, .06f, .05f, .95f); GUI.DrawTexture(new Rect(x - 2, y - 2, 144, 12), Texture2D.whiteTexture);
            float ratio = alert && !healthVisible ? brain.AlertRatio : brain.Health.Current / (float)brain.Health.Maximum;
            GUI.color = alert && !healthVisible ? new Color(1f, .72f, .15f) : new Color(.8f, .14f, .12f);
            GUI.DrawTexture(new Rect(x, y, 140f * ratio, 8), Texture2D.whiteTexture);
            if (healthVisible)
            {
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(brain.Health.VisibleUntil - Time.time));
                GUI.Label(new Rect(x, y + 9, 140, 21), brain.Health.Current + " / " + brain.Health.Maximum, label);
            }
#if UNITY_EDITOR
            if (brain.showState)
            {
                GUI.color = Color.white;
                GUI.Label(new Rect(x - 30, y + 31, 200, 22), brain.State + "  " + brain.StateTime.ToString("F1") + "s", label);
            }
#endif
            GUI.color = old;
        }
    }
}
