using UnityEngine;

namespace FantasyKingdom.Quests
{
    /// <summary>Responsive journal and tracker using the QuestUI resource artwork.</summary>
    public sealed class QuestJournal : MonoBehaviour
    {
        static QuestJournal instance;
        static QuestKind? filter;
        static string selectedId;
        static Vector2 listScroll, detailScroll;
        static int statusTab;
        static string abandonPending;
        static string acceptedToast;
        static float acceptedToastUntil;
        static bool trackerExpanded = true;
        static QuestSystem subscribedSystem;
        static GUIStyle titleStyle, headerStyle, textStyle, smallStyle, rowStyle, buttonStyle, detailTitleStyle, hudTitleStyle, hudTextStyle;
        static Texture2D pixel;
        static readonly Color ink = new Color(.22f, .14f, .08f), muted = new Color(.39f, .29f, .17f);
        static readonly Color gold = new Color(.72f, .48f, .14f), paper = new Color(.91f, .81f, .62f), dark = new Color(.20f, .12f, .075f);
        public static bool IsOpen { get; private set; }
        public static bool IsAnyModalOpen => IsOpen || ShopUI.IsOpen || InventoryUI.IsOpen || FantasyKingdom.Saving.SaveUI.IsOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead;

        void Awake() { if (instance && instance != this) { Destroy(gameObject); return; } instance = this; DontDestroyOnLoad(gameObject); }
        void OnEnable() { Subscribe(); }
        void Start() { Subscribe(); }
        void Update() { if (subscribedSystem != QuestSystem.Instance) Subscribe(); }
        void OnDisable() { Unsubscribe(); }
        void OnDestroy() { Unsubscribe(); if (instance == this) { Close(); instance = null; } }
        void Subscribe()
        {
            if (subscribedSystem == QuestSystem.Instance) return;
            Unsubscribe(); subscribedSystem = QuestSystem.Instance;
            if (subscribedSystem) subscribedSystem.QuestAccepted += HandleQuestAccepted;
        }
        void Unsubscribe() { if (subscribedSystem) subscribedSystem.QuestAccepted -= HandleQuestAccepted; subscribedSystem = null; }
        static void HandleQuestAccepted(QuestDefinition q)
        {
            acceptedToast = q.title; acceptedToastUntil = Time.unscaledTime + 3.5f;
            selectedId = q.id; statusTab = 0; filter = null; listScroll = detailScroll = Vector2.zero;
        }

        static CursorLockMode oldLock;
        static bool oldVisible;
        static float oldTimeScale = 1f;
        public static void Toggle() { if (IsOpen) Close(); else Open(); }
        public static void Open() { if (FantasyKingdom.Saving.SaveUI.IsOpen || IsOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead) return; if (ShopUI.IsOpen) ShopUI.Close(); InventoryUI.Close(); oldLock = Cursor.lockState; oldVisible = Cursor.visible; oldTimeScale = Time.timeScale; IsOpen = true; Time.timeScale = 0f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true; EnsureSelection(); }
        public static void Close() { if (!IsOpen) return; IsOpen = false; abandonPending = null; Time.timeScale = oldTimeScale; Cursor.lockState = oldLock; Cursor.visible = oldVisible; }

        static void EnsureSelection()
        {
            var system = QuestSystem.Instance; if (!system) return;
            var selected = system.Find(selectedId);
            if (selected != null && Matches(selected)) return;
            selectedId = null;
            foreach (var q in system.Quests) if (Matches(q)) { selectedId = q.id; break; }
        }

        void OnGUI()
        {
            if (!QuestSystem.Instance || ShopUI.IsOpen || InventoryUI.IsOpen || FantasyKingdom.Saving.SaveUI.IsOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead) return;
            InitStyles();
            float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1100f, Screen.height / 720f));
            Matrix4x4 old = GUI.matrix; GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            float width = Mathf.Min(1080, Screen.width / scale - 32), height = Mathf.Min(680, Screen.height / scale - 32);
            Rect box = new Rect((Screen.width / scale - width) / 2, (Screen.height / scale - height) / 2, width, height);
            if (IsOpen) DrawFrame(box); else DrawHud(Screen.width / scale, Screen.height / scale);
            GUI.matrix = old;
        }

        void DrawFrame(Rect r)
        {
            GUI.color = new Color(0, 0, 0, .72f); GUI.DrawTexture(new Rect(0, 0, Screen.width / GUI.matrix.m00, Screen.height / GUI.matrix.m11), pixel); GUI.color = Color.white;
            DrawArt(r, "wood_panel", dark);
            DrawArt(new Rect(r.x + 24, r.y + 24, r.width - 48, r.height - 48), "parchment", paper);
            DrawArt(new Rect(r.x + 40, r.y + 36, r.width - 80, 58), "wood_cap", dark);
            GUI.Label(new Rect(r.x + 28, r.y + 39, r.width - 80, 48), "QUEST JOURNAL", titleStyle);
            DrawIcon(new Rect(r.center.x - 26, r.y + 2, 52, 52), "crest");
            if (GUI.Button(new Rect(r.xMax - 50, r.y + 18, 34, 32), "✕", buttonStyle)) Close();
            float top = r.y + 110, bottom = r.yMax - 58, leftW = r.width * .36f;
            DrawQuestList(new Rect(r.x + 20, top, leftW - 25, bottom - top));
            GUI.color = new Color(.67f, .49f, .25f); GUI.DrawTexture(new Rect(r.x + leftW, top, 2, bottom - top), pixel); GUI.color = Color.white;
            DrawDetails(new Rect(r.x + leftW + 22, top, r.width - leftW - 44, bottom - top));
            GUI.Label(new Rect(r.x + 30, r.yMax - 43, r.width - 60, 24), "J  JOURNAL     •     ESC  CLOSE          " + PlayerPrefs.GetInt("FKQuest.Gold") + " GOLD   ·   " + PlayerPrefs.GetInt("FKQuest.XP") + " XP", smallStyle);
        }

        void DrawQuestList(Rect area)
        {
            var system = QuestSystem.Instance;
            GUI.Label(new Rect(area.x, area.y, area.width - 80, 25), "QUESTS", headerStyle);
            GUI.Label(new Rect(area.xMax - 82, area.y, 82, 25), CountVisible() + " ENTRIES", smallStyle);
            float gap = 5, sw = (area.width - 10) / 3;
            string[] tabs = { "ACTIVE", "AVAILABLE", "COMPLETED" };
            for (int i = 0; i < tabs.Length; i++)
            {
                GUI.color = statusTab == i ? Color.white : new Color(.75f,.75f,.75f);
                if (GUI.Button(new Rect(area.x + i * (sw + gap), area.y + 28, sw, 27), tabs[i], buttonStyle)) { statusTab = i; listScroll = Vector2.zero; EnsureSelection(); }
            }
            GUI.color = Color.white;
            float fy = area.y + 62, bw = (area.width - gap * 3) / 4;
            FilterButton(new Rect(area.x, fy, bw, 28), "ALL", null);
            FilterButton(new Rect(area.x + bw + gap, fy, bw, 28), "MAIN", QuestKind.Main);
            FilterButton(new Rect(area.x + (bw + gap) * 2, fy, bw, 28), "SIDE", QuestKind.Side);
            FilterButton(new Rect(area.x + (bw + gap) * 3, fy, bw, 28), "BOUNTY", QuestKind.Bounty);
            Rect view = new Rect(area.x, fy + 36, area.width, area.height - 128);
            listScroll = GUI.BeginScrollView(view, listScroll, new Rect(0, 0, view.width - 16, CountVisible() * 78));
            float y = 0;
            foreach (var q in system.Quests)
            {
                if (!Matches(q)) continue;
                var row = new Rect(0, y, view.width - 18, 72);
                GUI.color = q.id == selectedId ? new Color(.77f, .59f, .31f, .55f) : new Color(.52f, .36f, .17f, .14f);
                GUI.DrawTexture(row, pixel); GUI.color = Color.white;
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) { selectedId = q.id; detailScroll = Vector2.zero; abandonPending = null; }
                DrawIcon(new Rect(7,y+15,34,34), q.kind == QuestKind.Main ? "icon_crown" : q.kind == QuestKind.Side ? "icon_scroll" : "icon_coin");
                GUI.Label(new Rect(row.x + 48, row.y + 4, row.width - 55, 39), q.title, rowStyle);
                GUI.Label(new Rect(row.x + 48, row.y + 43, row.width - 55, 16), q.location.ToUpperInvariant() + " · LV " + q.level, smallStyle);
                GUI.Label(new Rect(row.x + 48, row.y + 58, row.width - 55, 14), KindName(q.kind) + "     " + ProgressText(q), smallStyle);
                y += 78;
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(area.x, area.yMax - 28, area.width, 24), CountVisible() + " QUESTS   ·   " + (string.IsNullOrEmpty(system.TrackedQuestId) ? "0 TRACKED" : "1 TRACKED"), smallStyle);
        }

        void DrawDetails(Rect area)
        {
            var system = QuestSystem.Instance; var q = system.Find(selectedId);
            if (q == null || !Matches(q)) { GUI.Label(area, "No quests in this category.", textStyle); return; }
            GUI.Label(new Rect(area.x, area.y, area.width, 29), KindName(q.kind).ToUpperInvariant(), headerStyle);
            GUI.Label(new Rect(area.x, area.y + 28, area.width - 70, 44), q.title, detailTitleStyle);
            GUI.Label(new Rect(area.x, area.y + 72, area.width, 23), q.location.ToUpperInvariant() + "   ·   LEVEL " + q.level + "   ·   " + q.objectives.Count + " OBJECTIVES", smallStyle);
            GUI.color = gold; GUI.DrawTexture(new Rect(area.x, area.y + 100, area.width, 2), pixel); GUI.color = Color.white;
            var body = new Rect(area.x, area.y + 111, area.width, area.height - 180);
            float contentWidth = body.width - 20;
            float descriptionHeight = textStyle.CalcHeight(new GUIContent(q.description), contentWidth);
            float objStart = 63 + descriptionHeight;
            float rewardY = objStart + 40 + q.objectives.Count * 35;
            float rewardHeight = rowStyle.CalcHeight(new GUIContent(q.goldReward + " Gold     " + q.experienceReward + " XP     " + q.itemReward), contentWidth);
            detailScroll = GUI.BeginScrollView(body, detailScroll, new Rect(0, 0, contentWidth, rewardY + 30 + rewardHeight));
            GUI.Label(new Rect(0, 0, contentWidth, 24), q.giver, rowStyle);
            GUI.Label(new Rect(0, 25, contentWidth, 18), "Quest giver", smallStyle);
            GUI.Label(new Rect(0, 48, contentWidth, descriptionHeight), q.description, textStyle);
            GUI.Label(new Rect(0, objStart, contentWidth, 24), "OBJECTIVES", headerStyle);
            int complete = 0;
            for (int i = 0; i < q.objectives.Count; i++)
            {
                var o = q.objectives[i]; if (o.Complete) complete++;
                float yy = objStart + 31 + i * 35;
                DrawIcon(new Rect(0, yy+3, 18, 18), o.Complete ? "check_mark" : "check_box");
                GUI.Label(new Rect(28, yy, contentWidth - 82, 30), o.description, textStyle);
                GUI.Label(new Rect(contentWidth - 52, yy, 50, 26), system.GetProgress(q.id, i) + "/" + Mathf.Max(1, o.required), smallStyle);
            }
            GUI.Label(new Rect(0, rewardY, contentWidth, 26), "REWARDS", headerStyle);
            GUI.Label(new Rect(0, rewardY + 26, contentWidth, rewardHeight), q.goldReward + " Gold     " + q.experienceReward + " XP     " + q.itemReward, rowStyle);
            GUI.EndScrollView();
            float buttonsY = area.yMax - 44, third = (area.width - 16) / 3;
            if (!system.IsAccepted(q.id))
            {
                if (system.IsClaimed(q.id)) GUI.Label(new Rect(area.x,buttonsY,area.width,40), "COMPLETED — REWARDS CLAIMED", headerStyle);
                else if (GUI.Button(new Rect(area.x, buttonsY, area.width, 40), "ACCEPT QUEST", buttonStyle)) { system.Accept(q.id); statusTab = 0; EnsureSelection(); }
                return;
            }
            if (abandonPending == q.id)
            {
                GUI.Label(new Rect(area.x, buttonsY-24, area.width,22), "Abandon this quest? Progress resets when accepted again.", smallStyle);
                if (GUI.Button(new Rect(area.x,buttonsY,(area.width-10)/2,40), "CONFIRM ABANDON",buttonStyle)) { system.Abandon(q.id); abandonPending = null; EnsureSelection(); }
                if (GUI.Button(new Rect(area.center.x+5,buttonsY,(area.width-10)/2,40), "CANCEL",buttonStyle)) abandonPending = null;
                return;
            }
            string trackLabel = system.TrackedQuestId == q.id ? "TRACKING" : "TRACK QUEST";
            if (GUI.Button(new Rect(area.x, buttonsY, third, 40), trackLabel, buttonStyle)) system.Track(q.id);
            if (GUI.Button(new Rect(area.x + third + 8, buttonsY, third, 40), "ABANDON", buttonStyle)) abandonPending = q.id;
            GUI.enabled = system.IsComplete(q) && system.CanReceiveReward(q);
            string claimLabel = system.IsClaimed(q.id) ? "CLAIMED" : !system.CanReceiveReward(q) ? "BACKPACK FULL" : "CLAIM REWARDS";
            if (GUI.Button(new Rect(area.x + (third + 8) * 2, buttonsY, third, 40), claimLabel, buttonStyle) && !system.IsClaimed(q.id)) { system.Claim(q.id); EnsureSelection(); }
            GUI.enabled = true;
            if (system.TrackedQuestId == q.id)
                GUI.Label(new Rect(area.x, buttonsY - 24, area.width, 20), "CURRENTLY TRACKED", smallStyle);
        }

        static bool Matches(QuestDefinition q)
        {
            var s = QuestSystem.Instance;
            return q != null && s && (!filter.HasValue || q.kind == filter.Value) && (statusTab == 0 ? s.IsAccepted(q.id) : statusTab == 1 ? !s.IsAccepted(q.id) && !s.IsClaimed(q.id) : s.IsClaimed(q.id));
        }
        static int CountVisible() { int n = 0; var s = QuestSystem.Instance; if (!s) return 0; foreach (var q in s.Quests) if (Matches(q)) n++; return n; }
        static string ProgressText(QuestDefinition q) { int done = 0; foreach (var o in q.objectives) if (o.Complete) done++; return done + " / " + q.objectives.Count; }
        static string KindName(QuestKind kind) => kind == QuestKind.Main ? "MAIN QUEST" : kind == QuestKind.Side ? "SIDE QUEST" : "BOUNTY";
        static void FilterButton(Rect rect, string label, QuestKind? kind)
        {
            bool active = filter == kind; GUI.color = active ? new Color(.72f, .51f, .25f) : new Color(.39f, .29f, .18f);
            if (GUI.Button(rect, label, buttonStyle)) { filter = kind; listScroll = Vector2.zero; detailScroll = Vector2.zero; abandonPending = null; EnsureSelection(); } GUI.color = Color.white;
        }
        void DrawHud(float screenWidth, float screenHeight)
        {
            var s = QuestSystem.Instance; var q = s.Find(s.TrackedQuestId);
            if (Time.unscaledTime < acceptedToastUntil)
            {
                var banner = new Rect((screenWidth-480)/2, 18, 480, 70);
                DrawArt(banner,"ribbon_banner",new Color(.36f,.08f,.07f));
                GUI.Label(new Rect(banner.x+12,banner.y+5,banner.width-24,23),"已接取任务",headerStyle);
                GUI.Label(new Rect(banner.x+12,banner.y+29,banner.width-24,35),HudText(acceptedToast),titleStyle);
            }
            var journalButton = new Rect(28,screenHeight-112,68,68);
            DrawArt(journalButton,"hud_button",gold);
            DrawIcon(new Rect(journalButton.x+14,journalButton.y+12,40,40),"icon_scroll");
            GUI.Label(new Rect(journalButton.x+45,journalButton.y+48,22,22),"J",buttonStyle);
            if (GUI.Button(journalButton,GUIContent.none,GUIStyle.none)) Open();
            float titleHeight = q == null ? 0 : Mathf.Max(30, hudTitleStyle.CalcHeight(new GUIContent(HudText(q.title)), 256));
            float objectivesHeight = 0;
            if (q != null) foreach (var objective in q.objectives)
                objectivesHeight += Mathf.Max(25, hudTextStyle.CalcHeight(new GUIContent(HudText(objective.description)), 210) + 4);
            Rect rect = new Rect(screenWidth - 325, 25, 300, q == null || !trackerExpanded ? 62 : 47 + titleHeight + objectivesHeight + 50);
            DrawArt(rect, "wood_panel", dark);
            if (GUI.Button(new Rect(rect.x+12,rect.y+8,rect.width-24,36),"追踪任务",buttonStyle)) trackerExpanded = !trackerExpanded;
            DrawIcon(new Rect(rect.x+24,rect.y+17,18,18),"icon_crown");
            GUI.Label(new Rect(rect.xMax-38,rect.y+16,20,20),trackerExpanded ? "−" : "+",hudTextStyle);
            if (q == null) return;
            if (!trackerExpanded) return;
            DrawArt(new Rect(rect.x+10,rect.y+47,rect.width-20,rect.height-55),"parchment",paper);
            GUI.Label(new Rect(rect.x+22,rect.y+50,rect.width-44,titleHeight),HudText(q.title),hudTitleStyle);
            float objectiveY = rect.y + 50 + titleHeight;
            for (int i=0;i<q.objectives.Count;i++)
            {
                var o=q.objectives[i];
                float rowHeight = Mathf.Max(25, hudTextStyle.CalcHeight(new GUIContent(HudText(o.description)), 210) + 4);
                GUI.Label(new Rect(rect.x+22,objectiveY,210,rowHeight),HudText(o.description),hudTextStyle);
                GUI.Label(new Rect(rect.xMax-60,objectiveY,42,rowHeight),o.progress+"/"+Mathf.Max(1,o.required),hudTextStyle);
                objectiveY += rowHeight;
            }
            int total = 0, done = 0;
            foreach (var o in q.objectives) { total += Mathf.Max(1,o.required); done += Mathf.Min(o.progress,Mathf.Max(1,o.required)); }
            float ratio = total > 0 ? (float)done / total : 0f;
            Rect bar = new Rect(rect.x+22,objectiveY+4,rect.width-44,10);
            DrawArt(bar,"progress_bg",dark);
            if (ratio > 0f) DrawArt(new Rect(bar.x,bar.y,bar.width*ratio,bar.height),"progress_fill",gold);
            GUI.Label(new Rect(bar.x,bar.y+14,bar.width-44,22),HudText(q.location),hudTextStyle);
            GUI.Label(new Rect(bar.xMax-40,bar.y+14,40,22),Mathf.RoundToInt(ratio*100)+"%",hudTextStyle);
        }
        // Translate presentation only: objective descriptions are also gameplay lookup keys.
        static string HudText(string text) => text switch
        {
            "The Miller's Ledger" => "磨坊主的账本",
            "The Broken Well" => "损坏的水井",
            "Herbs for the Healer" => "医者所需的草药",
            "Wolves at the North Gate" => "北门狼患",
            "Bandits on the King's Road" => "王道上的强盗",
            "Millbrook Village" => "磨坊村",
            "Market Square" => "集市广场",
            "Chapel of Saint Aldric" => "圣奥尔德里克礼拜堂",
            "North Gate" => "北门",
            "King's Road" => "王道",
            "Search the abandoned mill" => "搜查废弃磨坊",
            "Recover the miller's ledger" => "找回磨坊主的账本",
            "Drive the goblins from the mill yard" => "赶走磨坊庭院的哥布林",
            "Inspect the dry well" => "检查干涸的水井",
            "Clear the blocked channel" => "疏通堵塞的水道",
            "Report back to Mara" => "向玛拉汇报",
            "Gather moonleaf" => "采集月叶草",
            "Deliver herbs to the chapel" => "将草药送到礼拜堂",
            "Defeat the wolves" => "击败狼群",
            "Return to the gate warden" => "向守门人复命",
            "Defeat road bandits" => "击败道路上的强盗",
            "Collect the bounty" => "领取赏金",
            _ => text
        };
        static void InitStyles()
        {
            if (!pixel) { pixel = new Texture2D(1, 1); pixel.SetPixel(0, 0, Color.white); pixel.Apply(); }
            if (titleStyle != null) return;
            var uiFont = Resources.Load<Font>("SaveUI/SaveFont");
            if (!uiFont) uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Noto Sans CJK SC", "SimSun", "Arial" }, 20);
            titleStyle = new GUIStyle(GUI.skin.label) { font = uiFont, fontSize = 27, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true }; titleStyle.normal.textColor = paper;
            detailTitleStyle = new GUIStyle(titleStyle) { fontSize = 23 }; detailTitleStyle.normal.textColor = ink;
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold }; headerStyle.normal.textColor = gold;
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, richText = true }; textStyle.normal.textColor = ink;
            smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft }; smallStyle.normal.textColor = muted;
            rowStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true }; rowStyle.normal.textColor = ink;
            hudTitleStyle = new GUIStyle(rowStyle) { font = uiFont, fontSize = 16 }; hudTitleStyle.normal.textColor = ink;
            hudTextStyle = new GUIStyle(smallStyle) { font = uiFont, fontSize = 12, wordWrap = true }; hudTextStyle.normal.textColor = ink;
            buttonStyle = new GUIStyle(GUI.skin.button) { font = uiFont, fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.textColor = paper; buttonStyle.hover.textColor = Color.white;
            buttonStyle.normal.background = Resources.Load<Texture2D>("QuestUI/Art/gold_button");
            buttonStyle.hover.background = buttonStyle.normal.background;
            buttonStyle.active.background = Resources.Load<Texture2D>("QuestUI/Art/stone_button");
            buttonStyle.border = new RectOffset(16,16,12,12);
            buttonStyle.normal.textColor = ink;
        }
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> art = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static readonly System.Collections.Generic.Dictionary<string, GUIStyle> artStyles = new System.Collections.Generic.Dictionary<string, GUIStyle>();
        static void DrawIcon(Rect rect, string name)
        {
            if (!art.TryGetValue(name, out var texture)) { texture = Resources.Load<Texture2D>("QuestUI/Art/" + name); art[name] = texture; }
            if (texture) GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
        }
        static void DrawArt(Rect rect, string name, Color fallback)
        {
            if (!art.TryGetValue(name, out var texture)) { texture = Resources.Load<Texture2D>("QuestUI/Art/" + name); art[name] = texture; }
            if (texture)
            {
                if (!artStyles.TryGetValue(name, out var style)) { style = new GUIStyle(); style.normal.background = texture; style.border = new RectOffset(32,32,32,32); artStyles[name] = style; }
                // Borders must fit inside both the source texture and the destination.
                int bx = Mathf.Max(0, Mathf.Min(32, texture.width / 2, Mathf.FloorToInt(rect.width / 2)));
                int by = Mathf.Max(0, Mathf.Min(32, texture.height / 2, Mathf.FloorToInt(rect.height / 2)));
                style.border.left = style.border.right = bx;
                style.border.top = style.border.bottom = by;
                GUI.Box(rect, GUIContent.none, style);
            }
            else { GUI.color = fallback; GUI.DrawTexture(rect,pixel); GUI.color = Color.white; }
        }
    }
}




