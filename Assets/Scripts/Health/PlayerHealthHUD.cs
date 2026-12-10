using System.Collections.Generic;
using UnityEngine;
using FantasyKingdom.Quests;

namespace FantasyKingdom.Health
{
    /// <summary>Resource artwork HUD. All feedback is event driven; no demo values or fake buffs.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHealthHUD : MonoBehaviour
    {
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, GUIStyle> frames = new Dictionary<string, GUIStyle>();
        struct Popup { public int amount; public float born; public Vector2 position; }
        readonly List<Popup> popups = new List<Popup>();
        InventorySystem bag;
        PlayerHealth player;
        GUIStyle nameStyle, small, value, label, popupStyle, title, button;
        float ghost, holdUntil, hurt;
        public float GhostRatio => ghost;
        void OnEnable()
        {
            player = GetComponent<PlayerHealth>();
            bag = InventorySystem.Ensure(); ghost = bag.Health / (float)InventorySystem.MaxHealth;
            bag.HealthChanged += Changed;
        }
        void OnDisable() { if (bag) bag.HealthChanged -= Changed; }
        void Changed(int before, int after)
        {
            float ratio = after / (float)InventorySystem.MaxHealth;
            if (after < before) { ghost = Mathf.Max(ghost, before / (float)InventorySystem.MaxHealth); holdUntil = Time.unscaledTime + .6f; hurt = .85f; }
            else ghost = ratio;
            if (before == 0 && after > 0) { ghost = ratio; hurt = 0f; popups.Clear(); return; }
            Vector2 pos = new Vector2(.5f, .47f);
            var camera = Camera.main;
            if (camera && player)
            {
                var point = camera.WorldToViewportPoint(player.transform.position + Vector3.up * 1.8f);
                if (point.z > 0f) pos = new Vector2(Mathf.Clamp(point.x,.12f,.88f), Mathf.Clamp(1f-point.y,.25f,.7f));
            }
            if (popups.Count >= 8) popups.RemoveAt(0);
            pos.x = Mathf.Clamp(pos.x + (popups.Count % 3 - 1) * .045f,.08f,.92f);
            pos.y -= (popups.Count % 3) * .035f;
            popups.Add(new Popup { amount = after-before, born = Time.unscaledTime, position = pos });
        }
        void Update()
        {
            if (!bag) return;
            float ratio = bag.Health / (float)InventorySystem.MaxHealth;
            if (Time.unscaledTime > holdUntil) ghost = Mathf.MoveTowards(ghost, ratio, Time.unscaledDeltaTime * .42f);
            hurt = Mathf.MoveTowards(hurt, 0f, Time.unscaledDeltaTime * 1.6f);
            popups.RemoveAll(p => Time.unscaledTime - p.born > 1.4f);
        }
        Texture2D Load(string key)
        {
            if (!art.TryGetValue(key, out var texture)) { texture = Resources.Load<Texture2D>("QuestUI/Art/" + key); art[key] = texture; }
            return texture;
        }
        void Icon(Rect r, string key)
        {
            var texture = Load(key); if (texture) GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit, true);
        }
        void Stretch(Rect r, string key)
        {
            var texture = Load(key); if (texture) GUI.DrawTexture(r, texture, ScaleMode.StretchToFill, true);
        }
        void Frame(Rect r, string key, int horizontal, int vertical = 0)
        {
            if (!frames.TryGetValue(key, out var style))
            {
                style = new GUIStyle { border = new RectOffset(horizontal,horizontal,vertical,vertical) };
                style.normal.background = Load(key); frames[key] = style;
            }
            GUI.Box(r,GUIContent.none,style);
        }
        static GUIStyle Style(int size, TextAnchor alignment, Color color, bool bold = false)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = alignment, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
            s.normal.textColor = color; return s;
        }
        void Init()
        {
            if (nameStyle != null) return;
            var cream = new Color(.97f,.9f,.74f);
            nameStyle = Style(15,TextAnchor.MiddleLeft,cream,true);
            small = Style(12,TextAnchor.MiddleLeft,new Color(.83f,.71f,.51f));
            value = Style(16,TextAnchor.MiddleRight,cream,true);
            label = Style(13,TextAnchor.MiddleCenter,cream,true);
            popupStyle = Style(32,TextAnchor.MiddleCenter,Color.white,true);
            title = Style(34,TextAnchor.MiddleCenter,cream,true);
            button = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, border = new RectOffset(16,16,12,12) };
            foreach (var state in new[] { button.normal,button.hover,button.active,button.focused })
            { state.background = Load("gold_button"); state.textColor = new Color(.22f,.13f,.07f); }
        }
        void Text(Rect r, string content, GUIStyle style)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(.08f,.035f,.02f,old.a);
            GUI.Label(new Rect(r.x+1,r.y+2,r.width,r.height),content,style);
            style.normal.textColor = old; GUI.Label(r,content,style);
        }
        void OnGUI()
        {
            if (!player || player != PlayerHealth.Active || !bag) return;
            Init();
            var matrix = GUI.matrix; var color = GUI.color; int depth = GUI.depth; bool enabled = GUI.enabled;
            try
            {
                float scale = Mathf.Max(.1f,Mathf.Min(Screen.width/1920f,Screen.height/1080f));
                GUI.matrix = Matrix4x4.Scale(Vector3.one*scale);
                float w = Screen.width/scale, h = Screen.height/scale;
                GUI.depth = -5; GUI.color = Color.white; GUI.enabled = true;
                bool low = player.IsLow, dead = player.IsDead;
                if (!QuestJournal.IsAnyModalOpen || dead)
                {
                    float alpha = Mathf.Max(hurt,low ? .35f + .13f*Mathf.Sin(Time.unscaledTime*3.5f) : 0f);
                    if (alpha > 0f) { GUI.color = new Color(1,1,1,alpha); Stretch(new Rect(0,0,w,h),"vignette_hurt"); GUI.color = Color.white; }
                    DrawHud(low,dead);
                    foreach (var p in popups)
                    {
                        float age = Time.unscaledTime-p.born;
                        float a = Mathf.Clamp01((1.4f-age)*2.5f);
                        popupStyle.normal.textColor = p.amount < 0 ? new Color(1,.3f,.25f,a) : new Color(.51f,.87f,.36f,a);
                        Text(new Rect(p.position.x*w-80,p.position.y*h-age*65,160,44),(p.amount>0?"+":"")+p.amount,popupStyle);
                    }
                    if (low)
                    {
                        Frame(new Rect(w/2-230,150,460,44),"plaque",20,12);
                        Text(new Rect(w/2-225,150,450,44),"YOU ARE WOUNDED  ·  FIND A HEALER",label);
                    }
                    if (Time.unscaledTime < player.MessageUntil)
                    {
                        Frame(new Rect(w/2-320,h-155,640,42),"plaque",20,12);
                        Text(new Rect(w/2-310,h-155,620,42),player.Message,label);
                    }
                }
                if (dead) DrawDeath(w,h);
            }
            finally { GUI.matrix = matrix; GUI.color = color; GUI.depth = depth; GUI.enabled = enabled; }
        }
        void DrawHud(bool low, bool dead)
        {
            Icon(new Rect(48,46,132,132),"portrait_frame");
            Icon(new Rect(80,77,68,68),"sil_portrait");
            Icon(new Rect(134,132,58,58),dead ? "icon_skull" : "icon_heart");
            Text(new Rect(196,43,470,28),"KNIGHT   ·   SEVEN BELLS",nameStyle);
            if (low) { Frame(new Rect(682,80,168,38),"tag_ribbon",30,10); Text(new Rect(688,80,150,38),"LOW HEALTH",label); }
            Bar(new Rect(196,76,470,48),dead ? 0f : bag.Health/(float)InventorySystem.MaxHealth,
                dead ? 0f : ghost,low ? "bar_fill_hp_low":"bar_fill_hp",bag.Health+" / "+InventorySystem.MaxHealth,true);
            Bar(new Rect(196,130,380,34),bag.Mana/100f,0f,"bar_fill_mana",bag.Mana+" / 100",false);
            Frame(new Rect(196,178,48,48),"buff_slot",14,14);
            Icon(new Rect(205,185,30,30),"icon_potion_red");
            Text(new Rect(254,179,280,24),"E  QUICK HEAL   ·   "+bag.Count("Healing Potion")+" LEFT",nameStyle);
            Text(new Rect(254,202,320,22),player.PotionRemaining>0f ? "READY IN "+player.PotionRemaining.ToString("0.0")+"s" : "RESTORES 40 HP   ·   Q MARKET",small);
        }
        void Bar(Rect r, float ratio, float trailing, string fill, string content, bool ticks)
        {
            Frame(r,"bar_frame",40);
            var inner = new Rect(r.x+40,r.y+r.height*.15f,r.width-80,r.height*.7f);
            Frame(inner,"bar_track",24);
            // Clip a full-width fill: even one hit point remains visible, with no stretched end caps.
            if (trailing > ratio) Fill(inner,trailing,"bar_fill_ghost");
            Fill(inner,ratio,fill);
            if (ticks) for (int i=1;i<8;i++) Stretch(new Rect(inner.x+inner.width*i/8f-1,inner.y,2,inner.height),"bar_tick");
            var old = value.normal.textColor;
            if (player.IsLow && ticks) value.normal.textColor = new Color(1,.8f,.64f);
            Text(new Rect(inner.x+8,inner.y,inner.width-18,inner.height),content,value);
            value.normal.textColor = old;
        }
        void Fill(Rect r, float ratio, string key)
        {
            ratio = Mathf.Clamp01(ratio); if (ratio <= 0f) return;
            GUI.BeginGroup(new Rect(r.x,r.y,r.width*ratio,r.height));
            Stretch(new Rect(0,0,r.width,r.height),key);
            GUI.EndGroup();
        }
        void DrawDeath(float w, float h)
        {
            GUI.depth = -50;
            GUI.color = new Color(0,0,0,.7f); GUI.DrawTexture(new Rect(0,0,w,h),Texture2D.whiteTexture); GUI.color = Color.white;
            var panel = new Rect(w/2-310,h/2-180,620,360);
            Frame(panel,"wood_panel",26,26);
            Icon(new Rect(w/2-38,panel.y+26,76,76),"icon_skull");
            Text(new Rect(panel.x+20,panel.y+113,580,55),"YOU HAVE FALLEN",title);
            Text(new Rect(panel.x+30,panel.y+172,560,40),"Return to your last checkpoint with full health.",label);
            if (GUI.Button(new Rect(w/2-150,panel.y+244,300,58),"RETURN TO CHECKPOINT",button)) player.Respawn();
        }
    }
}

