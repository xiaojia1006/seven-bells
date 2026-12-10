using System;
using System.Collections.Generic;
using UnityEngine;
using FantasyKingdom.Quests;
using FantasyKingdom.Health;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Saving
{
    public sealed class SaveUI : MonoBehaviour
    {
        static SaveUI instance;
        public static bool IsOpen { get; private set; }
        static CursorLockMode oldLock;
        static bool oldVisible;
        static float oldScale;
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, GUIStyle> frames = new Dictionary<string, GUIStyle>();
        readonly SaveRecord[] records = new SaveRecord[3];
        readonly bool[] occupied = new bool[3];
        GUIStyle title, subtitle, heading, body, muted, small, centered, dark;
        Font font;
        int selected, tab;
        string pending, message;
        SavePoint point;
        public static void Open(SavePoint source = null)
        {
            SaveSystem.Install();
            if (IsOpen || PlayerHealth.IsPlayerDead) return;
            QuestJournal.Close(); ShopUI.Close(); InventoryUI.Close();
            oldLock = Cursor.lockState; oldVisible = Cursor.visible; oldScale = Time.timeScale;
            IsOpen = true; Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            instance.point = source; instance.tab = source ? 0 : 1; instance.pending = null; instance.message = null; instance.Refresh();
        }
        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; Time.timeScale = oldScale; Cursor.lockState = oldLock; Cursor.visible = oldVisible;
            if (instance) instance.pending = null;
        }
        void Awake() { instance = this; }
        void OnDisable() { Close(); }
        void OnDestroy() { if (instance == this) { Close(); instance = null; } if (font) Destroy(font); }
        void Refresh()
        {
            for (int i = 0; i < 3; i++) { occupied[i] = SaveSystem.Instance.Exists(i); records[i] = SaveSystem.Instance.Read(i); }
        }
        void Update()
        {
            if (!Application.isFocused) return;
            bool interact = false, browse = false, escape = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null) { interact = k.eKey.wasPressedThisFrame; browse = k.f6Key.wasPressedThisFrame; escape = k.escapeKey.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            interact = Input.GetKeyDown(KeyCode.E); browse = Input.GetKeyDown(KeyCode.F6); escape = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (IsOpen)
            {
                if (escape) { if (pending != null) pending = null; else Close(); }
                else if (interact && tab == 0 && pending == null) Request("save");
                return;
            }
            if (QuestJournal.IsAnyModalOpen) return;
            if (browse) Open();
            else if (interact) { var nearest = SavePoint.Nearest(); if (nearest) Open(nearest); }
        }
        Texture2D Texture(string key)
        {
            if (!textures.TryGetValue(key, out var t)) { t = Resources.Load<Texture2D>("SaveUI/Art/" + key); textures[key] = t; }
            return t;
        }
        void Art(Rect r, string key, int border = 0)
        {
            var t = Texture(key); if (!t) return;
            if (border == 0) { GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true); return; }
            if (!frames.TryGetValue(key, out var style)) { style = new GUIStyle { border = new RectOffset(border,border,border,border) }; style.normal.background = t; frames[key] = style; }
            GUI.Box(r, GUIContent.none, style);
        }
        void Icon(Rect r, string key) { var t = Texture(key); if (t) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit); }
        void Shade(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
        GUIStyle Style(int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var s = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, alignment = align, clipping = TextClipping.Clip };
            s.normal.textColor = color; return s;
        }
        void Init()
        {
            if (title != null) return;
            font = Resources.Load<Font>("SaveUI/SaveFont");
            if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "SimSun", "Arial" }, 20);
            var gold = new Color(.97f,.83f,.49f); var cream = new Color(.97f,.92f,.82f); var dim = new Color(.85f,.74f,.54f);
            title = Style(25,gold,TextAnchor.MiddleCenter); subtitle = Style(13,dim,TextAnchor.MiddleCenter);
            heading = Style(20,gold); body = Style(15,cream); muted = Style(14,dim); small = Style(13,dim);
            centered = Style(16,cream,TextAnchor.MiddleCenter); dark = Style(16,new Color(.19f,.10f,.04f),TextAnchor.MiddleCenter);
        }
        bool Button(Rect r, string text, string art = "btn_secondary", bool primary = false)
        {
            Art(r,art,12); GUI.Label(r,text,primary ? dark : centered);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }
        void OnGUI()
        {
            Init();
            if (!IsOpen)
            {
                if (QuestJournal.IsAnyModalOpen) return;
                var nearest = SavePoint.Nearest(); if (!nearest) return;
                var r = new Rect(Screen.width/2f-220,Screen.height*.79f,440,52);
                Art(r,"tooltip_bg",16); GUI.Label(r,"[E] 封存 · " + nearest.location,centered); return;
            }
            var matrix = GUI.matrix; int depth = GUI.depth; var color = GUI.color; bool enabled = GUI.enabled;
            float scale = Mathf.Max(.1f,Mathf.Min(Screen.width/1280f,Screen.height/720f));
            GUI.matrix = Matrix4x4.Scale(Vector3.one*scale); GUI.depth = -100;
            float w = Screen.width/scale, h = Screen.height/scale;
            Shade(new Rect(0,0,w,h),new Color(.035f,.025f,.016f,.92f));
            GUI.BeginGroup(new Rect((w-1280)/2,(h-720)/2,1280,720));
            Draw(); GUI.EndGroup();
            GUI.matrix = matrix; GUI.depth = depth; GUI.color = color; GUI.enabled = enabled;
        }
        void Draw()
        {
            Art(new Rect(120,50,1040,620),"window_panel",44);
            Art(new Rect(130,58,1020,84),"window_header");
            GUI.Label(new Rect(270,66,740,32),"封 存 记 录",title);
            GUI.Label(new Rect(270,96,740,20),"七钟 · 王国残部",subtitle);
            Icon(new Rect(226,68,38,38),"icon_bell"); Icon(new Rect(1016,68,38,38),"icon_bell");
            Icon(new Rect(1090,58,56,56),"btn_close");
            if (GUI.Button(new Rect(1090,58,56,56),GUIContent.none,GUIStyle.none)) Close();
            bool modal = pending != null; GUI.enabled = !modal;
            string[] tabs = { "封 存", "读 取", "设 置" };
            for (int i = 0; i < 3; i++) if (Button(new Rect(180+i*170,150,160,48),tabs[i],i == tab ? "tab_active" : "tab_idle",i == tab)) { tab = i; message = null; }
            if (tab == 2) Settings();
            else
            {
                for (int i = 0; i < 3; i++) Slot(i);
                Details();
            }
            Art(new Rect(130,598,1020,64),"window_footer");
            GUI.Label(new Rect(190,621,650,24),message ?? (point ? point.location : "旅途中可读取记录；封存需要靠近火漆封存点"),small);
            GUI.Label(new Rect(925,620,190,24),tab == 0 && point && point.InRange ? "E 盖下火漆   Esc 返回" : "Esc 返回",small);
            GUI.enabled = true;
            if (modal) Confirm();
        }
        static string Duration(float seconds) { var t = TimeSpan.FromSeconds(Mathf.Max(0,seconds)); return ((int)t.TotalHours).ToString("00")+":"+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00"); }
        void Slot(int i)
        {
            float y = 218+i*126; var r = records[i];
            Art(new Rect(180,y,384,112),r == null ? "slot_card_empty" : selected == i ? "slot_card_selected" : "slot_card");
            Art(new Rect(190,y+8,96,96),r == null ? "thumb_frame_empty" : "thumb_frame");
            if (r != null)
            {
                Icon(new Rect(211,y+32,54,54),"icon_map_marker");
                GUI.Label(new Rect(300,y+11,202,27),r.location,heading);
                GUI.Label(new Rect(300,y+41,210,20),r.savedAt+" 封存",small);
                Icon(new Rect(300,y+69,18,18),"icon_clock"); GUI.Label(new Rect(322,y+66,95,23),Duration(r.playSeconds),small);
                Icon(new Rect(420,y+69,18,18),"icon_bell"); GUI.Label(new Rect(442,y+66,45,23),r.bells.Count+"/7",small);
                Icon(new Rect(500,y+28,56,56),"icon_wax_seal");
            }
            else
            {
                GUI.Label(new Rect(300,y+16,195,30),occupied[i] ? "封存记录损坏" : "空档位",heading);
                GUI.Label(new Rect(300,y+51,200,25),occupied[i] ? "可删除后重新封存" : "尚未封存",small);
                Icon(new Rect(506,y+34,44,44),occupied[i] ? "icon_warning" : "icon_plus");
            }
            if (GUI.Button(new Rect(180,y,384,112),GUIContent.none,GUIStyle.none)) { selected = i; message = null; }
        }
        void Details()
        {
            var r = records[selected];
            Art(new Rect(590,218,450,364),"tooltip_bg",16);
            Icon(new Rect(614,236,72,72),r == null ? "icon_plus" : "icon_wax_seal");
            GUI.Label(new Rect(700,245,310,32),r == null ? "第 "+(selected+1)+" 档 · 等待封存" : r.location,heading);
            GUI.Label(new Rect(700,281,310,22),r == null ? "在火漆封存点记录你的旅程" : "火漆封存点 · 手动封存",small);
            Art(new Rect(620,317,390,16),"divider_gold");
            Row(340,"icon_map_marker","所在位置",r?.location ?? (point ? point.location : "尚未封存"));
            Row(371,"icon_clock","游戏时长",r == null ? "—" : Duration(r.playSeconds));
            Row(402,"icon_bell","已鸣之钟",r == null ? "— / 7" : r.bells.Count+" / 7");
            Row(433,"icon_quill","封存时间",r?.savedAt ?? "—");
            Row(464,"icon_scroll","任务进度","");
            Art(new Rect(734,466,192,24),"bar_track");
            float progress = Mathf.Clamp01(r?.questProgress ?? 0);
            if (progress > 0) Art(new Rect(737,469,186*Mathf.Clamp01(progress),18),"bar_fill_gold");
            GUI.Label(new Rect(934,464,78,24),r == null ? "—" : Mathf.RoundToInt(progress*100)+"%",body);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && point && point.InRange;
            if (Button(new Rect(614,503,126,44),"封存进度","btn_primary",true)) Request("save");
            GUI.enabled = enabled && r != null;
            if (Button(new Rect(751,503,126,44),"读取")) Request("load");
            GUI.enabled = enabled && occupied[selected];
            if (Button(new Rect(888,503,126,44),"删除","btn_danger")) Request("delete");
            GUI.enabled = enabled;
        }
        void Row(float y,string icon,string key,string value)
        {
            Icon(new Rect(614,y,24,24),icon); GUI.Label(new Rect(648,y,85,24),key,muted); GUI.Label(new Rect(734,y,282,24),value,body);
        }
        void Settings()
        {
            Art(new Rect(180,218,860,364),"tooltip_bg",16);
            GUI.Label(new Rect(215,242,780,32),"封存规则",heading);
            string[] rules = { "靠近火漆封存点，按 E 打开封存记录。", "三个独立槽位；覆盖、读取和删除前需要确认。", "记录位置、生命、魔力、物品、装备、任务、金币和商店库存。", "F6 随时查看和读取记录；只有封存点附近可以保存。", "当前支持在对应的游戏场景中读取；游玩时长不计入菜单停留。", "已鸣之钟由钟楼交互写入；未敲响时显示 0 / 7。" };
            for (int i = 0; i < rules.Length; i++) GUI.Label(new Rect(215,292+i*37,790,30),rules[i],body);
        }
        void Request(string action)
        {
            if (action == "save" && (!point || !point.InRange)) { message = "请先靠近火漆封存点。"; return; }
            if (action == "save" && !occupied[selected]) { Execute(action); return; }
            pending = action;
        }
        void Execute(string action)
        {
            bool success = action == "save" ? SaveSystem.Instance.Seal(selected,point) : action == "load" ? SaveSystem.Instance.Load(selected) : SaveSystem.Instance.Delete(selected);
            pending = null; message = success ? action == "save" ? "火漆已封存，旅程已记录。" : "记录已删除。" : SaveSystem.Instance.Error;
            Refresh();
        }
        void Confirm()
        {
            Shade(new Rect(120,50,1040,620),new Color(0,0,0,.68f));
            Art(new Rect(448,240,384,224),"modal_small",18); Icon(new Rect(618,258,44,44),"icon_warning");
            string verb = pending == "save" ? "覆盖" : pending == "load" ? "读取" : "删除";
            GUI.Label(new Rect(465,309,350,30),"确认"+verb+"第 "+(selected+1)+" 档？",centered);
            GUI.Label(new Rect(465,344,350,25),pending == "load" ? "当前未封存的进度将被替换。" : "此操作无法撤销，请确认槽位。",subtitle);
            if (Button(new Rect(475,394,155,42),"确认"+verb,"btn_primary",true)) { string action = pending; Execute(action); }
            if (Button(new Rect(650,394,155,42),"取消")) pending = null;
        }
    }
}

