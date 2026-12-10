using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Quests
{
    /// <summary>Resource-driven backpack, equipment and item actions. No scene wiring required.</summary>
    public sealed class InventoryUI : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static bool IsTyping => IsOpen && instance && instance.searching;
        static InventoryUI instance;
        static CursorLockMode oldLock;
        static bool oldVisible;
        static float oldScale;
        readonly Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, GUIStyle> frames = new Dictionary<string, GUIStyle>();
        static readonly string[] Tabs = { "ALL", "WEAPONS", "ARMOR", "POTIONS", "GOODS" };
        static readonly string[] Silhouettes = { "", "head", "chest", "legs", "feet", "hands", "weapon", "shield", "ring", "amulet" };
        GUIStyle title, header, text, muted, light, count, button, field;
        string selected, search = "", pendingDiscard, toast, pressed, dragging;
        Vector2 pressPosition;
        float toastUntil;
        int tab, quantity = 1;
        bool lockedOnly, searching;
        InventorySystem Bag => InventorySystem.Instance;
        void Awake() { instance = this; }
        void OnDisable() { if (instance == this) Close(); }
        void OnDestroy() { if (instance == this) { Close(); instance = null; } }
        public static void Open()
        {
            if (FantasyKingdom.Saving.SaveUI.IsOpen) return;
            InventorySystem.Ensure();
            if (IsOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead) return;
            QuestJournal.Close(); ShopUI.Close();
            oldLock = Cursor.lockState; oldVisible = Cursor.visible; oldScale = Time.timeScale;
            IsOpen = true; Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; Time.timeScale = oldScale; Cursor.lockState = oldLock; Cursor.visible = oldVisible;
            if (instance) { instance.pendingDiscard = instance.pressed = instance.dragging = null; instance.searching = false; }
        }
        void Update()
        {
            if (!Application.isFocused) return;
            bool toggle = false, escape = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null) { toggle = kb.bKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame; escape = kb.escapeKey.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.I); escape = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (toggle && (!IsOpen || !searching)) { if (IsOpen) Close(); else Open(); }
            if (escape && IsOpen) { if (pendingDiscard != null) pendingDiscard = null; else Close(); }
        }
        void Init()
        {
            if (title != null) return;
            var ink = new Color(.23f, .15f, .09f);
            title = Style(26, new Color(.96f, .86f, .65f), TextAnchor.MiddleCenter, true);
            header = Style(13, new Color(.48f, .31f, .12f), TextAnchor.MiddleLeft, true);
            text = Style(14, ink); text.wordWrap = true;
            muted = Style(11, new Color(.43f, .33f, .22f)); muted.wordWrap = true;
            light = Style(12, new Color(.95f, .86f, .67f), TextAnchor.MiddleCenter);
            count = Style(12, Color.white, TextAnchor.LowerRight, true);
            button = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold, border = new RectOffset(14,14,10,10) };
            foreach (var s in new[] { button.normal, button.hover, button.active, button.focused }) { s.background = Load("gold_button"); s.textColor = ink; }
            field = new GUIStyle(GUI.skin.textField) { fontSize = 13, padding = new RectOffset(10,10,7,5) };
        }
        static GUIStyle Style(int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        { var s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = align, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal }; s.normal.textColor = color; return s; }
        Texture2D Load(string name) { if (!art.TryGetValue(name, out var t)) { t = Resources.Load<Texture2D>("QuestUI/Art/" + name); art[name] = t; } return t; }
        void Art(Rect r, string name)
        {
            var t = Load(name); if (!t) return;
            if (name.StartsWith("progress_") || name == "rule_gold") { GUI.DrawTexture(r,t,ScaleMode.StretchToFill,true); return; }
            if (!frames.TryGetValue(name,out var style))
            {
                int border = Mathf.Min(26,Mathf.Min(t.width,t.height)/3);
                style = new GUIStyle { border = new RectOffset(border,border,border,border) }; style.normal.background=t; frames[name]=style;
            }
            GUI.Box(r,GUIContent.none,style);
        }
        void Icon(Rect r, string name) { var t = Load(name); if (t) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true); }
        void Shade(Rect r, Color c) { var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
        void OnGUI()
        {
            if (!Bag) return;
            Init();
            var matrix = GUI.matrix; var color = GUI.color; bool enabled = GUI.enabled; int depth = GUI.depth;
            float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1180f, Screen.height / 760f));
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float w = Screen.width / scale, h = Screen.height / scale;
            if (IsOpen)
            {
                GUI.depth = -20; Shade(new Rect(0,0,w,h), new Color(.025f,.018f,.012f,.83f));
                Draw(new Rect((w-1140)/2,(h-710)/2,1140,710));
            }
            else if (!QuestJournal.IsAnyModalOpen)
            {
                var r = new Rect(w-254,h-90,230,58); Art(r, "wood_panel"); Icon(new Rect(r.x+12,r.y+10,38,38),"icon_backpack");
                GUI.Label(new Rect(r.x+55,r.y+9,160,20),"BACKPACK   "+Bag.UsedSlots+" / "+InventorySystem.Capacity,light);
                GUI.Label(new Rect(r.x+55,r.y+30,160,18),"B / I  OPEN BACKPACK",light);
            }
            GUI.matrix = matrix; GUI.color = color; GUI.enabled = enabled; GUI.depth = depth;
        }
        void Draw(Rect r)
        {
            Art(r,"wood_panel"); Art(new Rect(r.x+20,r.y+20,r.width-40,r.height-40),"parchment");
            Art(new Rect(r.x+34,r.y+32,r.width-68,67),"wood_cap");
            Icon(new Rect(r.x+53,r.y+39,48,48),"crest_bag");
            GUI.Label(new Rect(r.x+115,r.y+39,450,48),"ADVENTURER'S PACK",title);
            Icon(new Rect(r.xMax-275,r.y+53,22,22),"icon_coin");
            GUI.Label(new Rect(r.xMax-246,r.y+44,160,40),(QuestSystem.Instance ? QuestSystem.Instance.Gold : 0)+" GOLD",light);
            if (GUI.Button(new Rect(r.xMax-72,r.y+48,30,30),"",GUIStyle.none)) { Close(); return; }
            Icon(new Rect(r.xMax-69,r.y+51,24,24),"close_x");
            GUI.enabled = pendingDiscard == null;
            DrawEquipment(new Rect(r.x+42,r.y+114,208,500));
            Shade(new Rect(r.x+264,r.y+118,1,507),new Color(.55f,.37f,.16f,.5f));
            DrawGrid(new Rect(r.x+282,r.y+114,510,500));
            Shade(new Rect(r.x+808,r.y+118,1,507),new Color(.55f,.37f,.16f,.5f));
            DrawDetails(new Rect(r.x+827,r.y+114,268,507));
            GUI.enabled = true;
            Art(new Rect(r.x+40,r.yMax-70,r.width-80,2),"rule_gold");
            GUI.Label(new Rect(r.x+45,r.yMax-60,r.width-90,30),"B / I  BACKPACK    ·    ESC  CLOSE    ·    DOUBLE CLICK / RIGHT CLICK  EQUIP OR USE    ·    DRAG TO EQUIP / REORDER",muted);
            if (Time.unscaledTime < toastUntil)
            { Art(new Rect(r.center.x-240,r.yMax-113,480,37),"plaque"); GUI.Label(new Rect(r.center.x-233,r.yMax-111,466,32),toast,light); }
            if (pendingDiscard != null) DrawDiscard(r);
            var e = Event.current;
            if (pendingDiscard == null && e.type == EventType.MouseDrag && pressed != null && Vector2.Distance(e.mousePosition,pressPosition)>6) { dragging=pressed; e.Use(); }
            if (dragging != null) Icon(new Rect(e.mousePosition.x-24,e.mousePosition.y-24,48,48),Bag.Find(dragging).Icon);
            if (e.rawType == EventType.MouseUp) pressed=dragging=null;
        }
        void DrawEquipment(Rect a)
        {
            GUI.Label(new Rect(a.x,a.y,a.width,25),"EQUIPMENT",header);
            GUI.Label(new Rect(a.x,a.y+27,a.width,24),"Ready for the road",muted);
            for (int i=1;i<=9;i++)
            {
                var slot=(EquipmentSlot)i; string name=Bag.Equipped(slot);
                var cell=new Rect(a.x+8+((i-1)%3)*66,a.y+68+((i-1)/3)*91,60,60);
                Art(cell,"slot_equip"); Icon(Inset(cell,10),name==null?"sil_"+Silhouettes[i]:Bag.Find(name).Icon);
                GUI.Label(new Rect(cell.x-4,cell.yMax+3,68,18),slot.ToString().ToUpperInvariant(),muted);
                if (name != null) { Icon(new Rect(cell.xMax-18,cell.y+2,16,16),"badge_equipped"); if (GUI.Button(cell,GUIContent.none,GUIStyle.none)) { selected=name; quantity=1; } }
                if (dragging != null && cell.Contains(Event.current.mousePosition))
                {
                    bool valid=Bag.Find(dragging).Slot==slot; Art(cell,valid?"slot_drop_ok":"slot_drop_bad");
                    if (Event.current.type==EventType.MouseUp) { Say(valid && Bag.Equip(dragging,slot)?"Equipment updated.":"This item does not fit that slot."); Event.current.Use(); dragging=pressed=null; }
                }
            }
            GUI.Label(new Rect(a.x+8,a.y+352,a.width-16,28),"ATTACK  "+Bag.Attack+"     DEFENSE  "+Bag.Defense,header);
            Meter(new Rect(a.x+8,a.y+397,a.width-16,16),Bag.Health/100f,new Color(.7f,.25f,.18f),"HEALTH  "+Bag.Health+" / 100");
            Meter(new Rect(a.x+8,a.y+438,a.width-16,16),Bag.Mana/100f,new Color(.2f,.48f,.64f),"MANA  "+Bag.Mana+" / 100");
        }
        void Meter(Rect r,float value,Color color,string label)
        { GUI.Label(new Rect(r.x,r.y-22,r.width,20),label,muted); Art(r,"progress_bg"); var old=GUI.color; GUI.color=color; Art(new Rect(r.x,r.y,r.width*value,r.height),"progress_fill"); GUI.color=old; }
        List<string> Visible()
        {
            var list=new List<string>();
            foreach(var name in Bag.Names) if(Bag.Count(name)>0 && (tab==0||(int)Bag.Find(name).Category==tab-1) && (!lockedOnly||Bag.IsLocked(name)) && (search.Length==0||name.IndexOf(search,System.StringComparison.OrdinalIgnoreCase)>=0)) list.Add(name);
            return list;
        }
        void DrawGrid(Rect a)
        {
            GUI.Label(new Rect(a.x,a.y,240,25),"BELONGINGS",header);
            GUI.Label(new Rect(a.xMax-142,a.y,142,25),Bag.UsedSlots+" / 40 SLOTS",header);
            for(int i=0;i<Tabs.Length;i++) { var old=GUI.color; GUI.color=tab==i?Color.white:new Color(.72f,.65f,.52f); if(GUI.Button(new Rect(a.x+i*103,a.y+34,98,29),Tabs[i],button)) { tab=i; GUI.FocusControl(null); } GUI.color=old; }
            GUI.SetNextControlName("BagSearch"); search=GUI.TextField(new Rect(a.x,a.y+74,280,30),search,60,field);
            searching=GUI.GetNameOfFocusedControl()=="BagSearch";
            if(search.Length==0 && GUI.GetNameOfFocusedControl()!="BagSearch") GUI.Label(new Rect(a.x+10,a.y+75,250,28),"Search belongings…",muted);
            if(GUI.Button(new Rect(a.x+288,a.y+74,91,30),lockedOnly?"LOCKED":"ALL ITEMS",button))lockedOnly=!lockedOnly;
            if(GUI.Button(new Rect(a.x+387,a.y+74,123,30),"SORT PACK",button)) { Bag.Sort(); Say("Pack sorted by type and name."); }
            var list=Visible();
            for(int i=0;i<InventorySystem.Capacity;i++)
            {
                var cell=new Rect(a.x+(i%8)*64,a.y+120+(i/8)*67,60,60);
                string name=i<list.Count?list[i]:null;
                Art(cell,name==null?"slot_empty":"slot_"+Bag.Find(name).Rarity.ToLowerInvariant());
                if(name==null)continue;
                Icon(Inset(cell,9),Bag.Find(name).Icon);
                if(selected==name)Art(cell,"slot_selected");
                if(Bag.IsEquipped(name))Icon(new Rect(cell.x+3,cell.y+3,16,16),"badge_equipped");
                if(Bag.IsLocked(name))Icon(new Rect(cell.xMax-19,cell.y+3,16,16),"badge_lock");
                if(Bag.Count(name)>1) { Shade(new Rect(cell.x+22,cell.yMax-19,35,16),new Color(0,0,0,.65f)); GUI.Label(new Rect(cell.x+3,cell.y+3,cell.width-7,cell.height-7),Bag.Count(name).ToString(),count); }
                var e=Event.current;
                if(GUI.enabled && cell.Contains(e.mousePosition))
                {
                    if(e.type==EventType.MouseDown) { selected=name; quantity=1; GUI.FocusControl(null); if(e.button==1||e.clickCount==2)Act(name); else { pressed=name; pressPosition=e.mousePosition; } e.Use(); }
                    if(e.type==EventType.MouseUp && dragging!=null) { Bag.Swap(dragging,name); dragging=pressed=null; e.Use(); }
                }
            }
            if(list.Count==0)GUI.Label(new Rect(a.x+40,a.y+232,a.width-80,70),Bag.UsedSlots==0?"Your pack is empty.\nBuy supplies at the market or earn quest rewards.":"No matching items.",light);
            Icon(new Rect(a.x,a.y+465,24,24),"icon_weight");
            GUI.Label(new Rect(a.x+30,a.y+464,225,26),Bag.Weight.ToString("0.0")+" kg  ·  TOTAL WEIGHT",muted);
            GUI.Label(new Rect(a.x+270,a.y+464,240,26),list.Count+" ITEM TYPES  ·  STACKED",muted);
        }
        void DrawDetails(Rect a)
        {
            GUI.Label(new Rect(a.x,a.y,a.width,25),"ITEM DETAILS",header);
            if(selected==null||Bag.Count(selected)==0) { selected=null; Icon(new Rect(a.x+84,a.y+110,100,100),"icon_backpack"); GUI.Label(new Rect(a.x+15,a.y+232,a.width-30,76),"Select an item to inspect it.\nDrag equipment onto its matching slot.",text); return; }
            var item=Bag.Find(selected);
            var preview=new Rect(a.center.x-55,a.y+36,110,110); Art(preview,"slot_"+item.Rarity.ToLowerInvariant()); Icon(Inset(preview,16),item.Icon);
            GUI.Label(new Rect(a.x,a.y+155,a.width,45),selected,new GUIStyle(text){fontSize=20,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter});
            GUI.Label(new Rect(a.x,a.y+203,a.width,24),item.Rarity+"  ·  "+(item.QuestItem?"QUEST ITEM":item.Category.ToString().ToUpperInvariant()),header);
            GUI.Label(new Rect(a.x,a.y+234,a.width,62),item.Description,text);
            string effect=item.Slot!=EquipmentSlot.None?"+"+item.Power+(item.Slot==EquipmentSlot.Weapon?" Attack":" Defense")+"  ·  "+item.Slot:item.RestoreHealth>0?"Restores "+item.RestoreHealth+" health":item.RestoreMana>0?"Restores "+item.RestoreMana+" mana":"Trade goods / adventure keepsake";
            GUI.Label(new Rect(a.x,a.y+301,a.width,27),effect,header);
            GUI.Label(new Rect(a.x,a.y+335,a.width,22),"OWNED  "+Bag.Count(selected)+"     WEIGHT  "+item.Weight.ToString("0.0")+" kg",muted);
            bool enabled=GUI.enabled; GUI.enabled=enabled&&(item.Slot!=EquipmentSlot.None||item.Consumable);
            if(GUI.Button(new Rect(a.x,a.y+370,a.width,37),Bag.IsEquipped(selected)?"UNEQUIP":item.Slot!=EquipmentSlot.None?"EQUIP ITEM":"USE ITEM",button))Act(selected);
            GUI.enabled=enabled;
            if(GUI.Button(new Rect(a.x,a.y+416,a.width,31),Bag.IsLocked(selected)?"UNLOCK ITEM":"LOCK ITEM",button))Bag.ToggleLock(selected);
            GUI.enabled=enabled&&!item.QuestItem&&Bag.Available(selected)>0;
            if(GUI.Button(new Rect(a.x,a.y+457,a.width,31),"DISCARD…",button)) { pendingDiscard=selected; quantity=1; }
            GUI.enabled=enabled;
            if(Bag.IsEquipped(selected)||Bag.IsLocked(selected)||item.QuestItem)GUI.Label(new Rect(a.x,a.y+490,a.width,20),"Protected from sale / discard",muted);
        }
        void Act(string name)
        {
            var item=Bag.Find(name);
            if(item.Slot!=EquipmentSlot.None) { bool remove=Bag.IsEquipped(name); bool ok=remove?Bag.Unequip(name):Bag.Equip(name); Say(ok?(remove?"Item unequipped.":"Item equipped."): "Unable to equip item."); }
            else if(item.Consumable)Say(Bag.Use(name)?"Used "+name+".":Bag.IsLocked(name)?"Unlock this item before using it.":"Already full. Item was kept.");
            else Say("Keep this item for quests or sell it at the market.");
        }
        void DrawDiscard(Rect r)
        {
            Shade(r,new Color(0,0,0,.76f)); var a=new Rect(r.center.x-230,r.center.y-143,460,286); Art(a,"wood_panel"); Art(Inset(a,16),"parchment");
            GUI.Label(new Rect(a.x+30,a.y+25,400,30),"DISCARD ITEM?",header);
            GUI.Label(new Rect(a.x+30,a.y+62,400,52),pendingDiscard+"\nDiscarded items cannot be recovered.",text);
            quantity=Mathf.Clamp(quantity,1,Mathf.Max(1,Bag.Available(pendingDiscard)));
            if(GUI.Button(new Rect(a.x+90,a.y+127,38,32),"−",button))quantity=Mathf.Max(1,quantity-1);
            GUI.Label(new Rect(a.x+137,a.y+127,100,32),quantity.ToString(),header);
            if(GUI.Button(new Rect(a.x+240,a.y+127,38,32),"+",button))quantity=Mathf.Min(Bag.Available(pendingDiscard),quantity+1);
            if(GUI.Button(new Rect(a.x+292,a.y+127,75,32),"MAX",button))quantity=Bag.Available(pendingDiscard);
            if(GUI.Button(new Rect(a.x+30,a.y+209,190,38),"KEEP ITEM",button))pendingDiscard=null;
            if(GUI.Button(new Rect(a.x+240,a.y+209,190,38),"DISCARD",button)) { bool ok=Bag.Discard(pendingDiscard,quantity); Say(ok?"Items discarded.":"This item is protected."); pendingDiscard=null; }
        }
        static Rect Inset(Rect r,float n)=>new Rect(r.x+n,r.y+n,r.width-2*n,r.height-2*n);
        void Say(string message) { toast=message; toastUntil=Time.unscaledTime+3; }
    }
}

