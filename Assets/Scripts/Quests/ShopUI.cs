using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Quests
{
    public sealed class ShopUI : MonoBehaviour
    {
        static readonly string[] Tabs = { "ALL", "WEAPONS", "ARMOR", "POTIONS", "GOODS" };
        static readonly Dictionary<string, Texture2D> Art = new Dictionary<string, Texture2D>();
        static GUIStyle heading, body, small, title, button, card;
        static Texture2D pixel;
        static bool open, confirm;
        static int tab, selected, quantity = 1;
        static Vector2 scroll;
        static CursorLockMode previousLock;
        static bool previousVisible;
        static float previousScale;
        public static bool IsOpen => open;
        static ShopSystem Shop => ShopSystem.Instance;

        void Update()
        {
            if (!Application.isFocused) return;
            bool toggle = false, escape = false;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current; if (keyboard != null) { toggle = keyboard.qKey.wasPressedThisFrame; escape = keyboard.escapeKey.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.Q); escape = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (toggle && !QuestJournal.IsOpen && !InventoryUI.IsTyping) { if (open) Close(); else Open(); }
            if (escape && open) { if (confirm) confirm = false; else Close(); }
        }
        public static void Open()
        {
            if (FantasyKingdom.Saving.SaveUI.IsOpen) return;
            if (open || FantasyKingdom.Health.PlayerHealth.IsPlayerDead || !Shop || !QuestSystem.Instance) return;
            if (QuestJournal.IsOpen) QuestJournal.Close();
            InventoryUI.Close();
            previousLock = Cursor.lockState; previousVisible = Cursor.visible; previousScale = Time.timeScale;
            open = true; confirm = false; Time.timeScale = 0; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        public static void Close() { if (!open) return; open = false; confirm = false; Time.timeScale = previousScale; Cursor.lockState = previousLock; Cursor.visible = previousVisible; }
        void OnDestroy() { if (open) Close(); }

        void OnGUI()
        {
            if (!Shop) return;
            Init();
            float scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1100f, Screen.height / 720f)); var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            float sw = Screen.width / scale, sh = Screen.height / scale;
            if (open) DrawShop(new Rect((sw - Mathf.Min(1080, sw - 32)) / 2, (sh - Mathf.Min(680, sh - 32)) / 2, Mathf.Min(1080, sw - 32), Mathf.Min(680, sh - 32)));
            else DrawPrompt(sw, sh);
            GUI.matrix = old;
        }
        void DrawPrompt(float sw, float sh)
        {
            if (QuestJournal.IsOpen || InventoryUI.IsOpen || FantasyKingdom.Health.PlayerHealth.IsPlayerDead) return;
            var r = new Rect(24, sh - 91, 260, 58); ArtBox(r, "wood_panel", new Color(.2f,.12f,.07f)); Icon(new Rect(r.x+12,r.y+9,38,38),"icon_cart");
            GUI.Label(new Rect(r.x+57,r.y+8,r.width-68,23), "MILLBROOK MARKET", heading);
            GUI.Label(new Rect(r.x+57,r.y+30,r.width-68,20), "Q  OPEN MARKET", small);
        }
        void DrawShop(Rect r)
        {
            GUI.color = new Color(0,0,0,.76f); GUI.DrawTexture(new Rect(0,0,Screen.width/GUI.matrix.m00,Screen.height/GUI.matrix.m11),pixel); GUI.color=Color.white;
            ArtBox(r,"wood_panel",new Color(.2f,.12f,.07f)); ArtBox(new Rect(r.x+24,r.y+24,r.width-48,r.height-48),"parchment",new Color(.91f,.81f,.62f));
            ArtBox(new Rect(r.x+40,r.y+36,r.width-80,58),"wood_cap",new Color(.2f,.12f,.07f));
            GUI.Label(new Rect(r.x+220,r.y+38,r.width-440,48),Shop.ShopName,title); Icon(new Rect(r.center.x-24,r.y+1,48,50),"crest_shop");
            ArtBox(new Rect(r.x+52,r.y+39,160,42),"plaque",new Color(.2f,.12f,.07f)); GUI.Label(new Rect(r.x+60,r.y+43,145,34),"✦  HONORED",heading);
            ArtBox(new Rect(r.xMax-238,r.y+39,160,42),"plaque",new Color(.2f,.12f,.07f)); Icon(new Rect(r.xMax-228,r.y+48,19,19),"icon_coin"); GUI.Label(new Rect(r.xMax-204,r.y+43,111,34),QuestSystem.Instance.Gold+" GOLD",heading);
            GUI.enabled = !confirm;
            if (GUI.Button(new Rect(r.xMax-65,r.y+38,36,36),"✕",button)) Close();
            float top=r.y+102, bottom=r.yMax-42, leftW=r.width*.53f;
            float gap=5, tabW=(leftW-20-gap*4)/5;
            for(int i=0;i<Tabs.Length;i++){GUI.color=tab==i?new Color(.72f,.51f,.25f):Color.white;if(GUI.Button(new Rect(r.x+20+i*(tabW+gap),top,tabW,26),Tabs[i],button))tab=i;} GUI.color=Color.white;
            DrawInventory(new Rect(r.x+20,top+32,leftW-28,bottom-top-35));
            GUI.color=new Color(.67f,.49f,.25f); GUI.DrawTexture(new Rect(r.x+leftW,top,2,bottom-top),pixel); GUI.color=Color.white;
            DrawDetails(new Rect(r.x+leftW+18,top,r.width-leftW-40,bottom-top));
            GUI.Label(new Rect(r.center.x-190,r.yMax-36,380,20),"Q  MARKET    ·    ESC  LEAVE    ·    CLICK ITEM TO SELECT",small);
            GUI.enabled = true;
            if(confirm) DrawConfirm(r);
        }
        void DrawInventory(Rect area)
        {
            int count=FilteredCount(); float gap=8, cw=(area.width-gap*4)/5, ch=Mathf.Min(100,(area.height-30)/4);
            var view=new Rect(area.x,area.y+29,area.width,area.height-29); float totalRows=Mathf.Ceil(count/5f);
            scroll=GUI.BeginScrollView(view,scroll,new Rect(0,0,view.width-14,totalRows*(ch+gap)));
            int visible=0; foreach(var item in Shop.Items){if(!Matches(item))continue;int x=visible%5,y=visible/5; Rect cell=new Rect(x*(cw+gap),y*(ch+gap),cw,ch);bool active=selected==IndexOf(item); GUI.color=active?new Color(.22f,.55f,.65f):Color.white;ArtBox(cell,active?"slot_rare":"slot_common",new Color(.18f,.12f,.08f));GUI.color=Color.white;
                Rect iconR=new Rect(cell.x+6,cell.y+5,cw-12,ch-32);Icon(iconR,item.icon);
                GUI.Label(new Rect(cell.x+5,cell.y+ch-47,cw-10,27),item.itemName,card);
                GUI.Label(new Rect(cell.x+5,cell.y+ch-22,cw-10,18),"● "+item.buyPrice+" G    ×"+Shop.Stock(item),small);
                if(GUI.Button(cell,GUIContent.none,GUIStyle.none)){selected=IndexOf(item);quantity=1;confirm=false;} visible++;
            } GUI.EndScrollView(); GUI.Label(new Rect(area.x,area.y,area.width,23),"WARES   ·   "+count+" ITEMS",heading);
        }
        void DrawDetails(Rect a)
        {
            var item=Selected(); if(item==null){GUI.Label(a,"暂无商品",body);return;}
            var iconR=new Rect(a.x,a.y,112,112); ArtBox(iconR,"slot_rare",new Color(.18f,.12f,.08f));Icon(new Rect(iconR.x+14,iconR.y+12,84,84),item.icon);
            GUI.Label(new Rect(a.x+124,a.y+2,a.width-125,45),item.itemName,title);GUI.Label(new Rect(a.x+124,a.y+48,a.width-125,24),item.rarity,heading);
            GUI.Label(new Rect(a.x+124,a.y+74,a.width-125,26),"IN STOCK  ·  "+Shop.Stock(item),small);
            GUI.Label(new Rect(a.x+124,a.y+96,a.width-125,24),"SELLS FOR  "+item.sellPrice+" G",heading);
            ArtBox(new Rect(a.x,a.y+122,a.width,2),"rule_gold",new Color(.67f,.49f,.25f));
            GUI.Label(new Rect(a.x,a.y+134,a.width,55),item.description,body);
            GUI.Label(new Rect(a.x,a.y+198,a.width,23),"OWNED  ·  "+QuestSystem.Instance.GetItemCount(item.itemName),small);
            GUI.Label(new Rect(a.x,a.y+231,a.width*.52f,20),"QUANTITY",heading);
            if(GUI.Button(new Rect(a.x,a.y+255,34,32),"−",button))quantity=Mathf.Max(1,quantity-1);
            GUI.Label(new Rect(a.x+39,a.y+255,45,32),quantity.ToString(),button);
            if(GUI.Button(new Rect(a.x+89,a.y+255,34,32),"+",button))quantity=Mathf.Min(Mathf.Max(1,Shop.Stock(item)),quantity+1);
            GUI.Label(new Rect(a.x+130,a.y+260,110,25),"MAX "+Shop.Stock(item),small);
            int total=(int)Mathf.Min(int.MaxValue,(long)item.buyPrice*quantity);
            var totalR=new Rect(a.x,a.y+300,a.width,61);ArtBox(totalR,"plaque",new Color(.2f,.12f,.07f));GUI.Label(new Rect(totalR.x+12,totalR.y+6,totalR.width-24,20),"TOTAL     ·     GOLD AFTER",heading);
            GUI.Label(new Rect(totalR.x+14,totalR.y+28,totalR.width-28,26),total+" G                         "+Mathf.Max(0,QuestSystem.Instance.Gold-total)+" G",title);
            float by=a.yMax-48; bool hasSpace=InventorySystem.Ensure().CanAdd(item.itemName,quantity); bool canBuy=Shop.Stock(item)>=quantity&&QuestSystem.Instance.Gold>=total&&hasSpace;
            GUI.enabled=!confirm&&InventorySystem.Ensure().Available(item.itemName)>0&&item.sellPrice>0;
            if(GUI.Button(new Rect(a.x,by,a.width*.38f,42),"SELL  ·  "+item.sellPrice+" G",button)){Shop.Sell(item,1);}
            GUI.enabled=!confirm&&canBuy;
            if(GUI.Button(new Rect(a.xMax-a.width*.58f,by,a.width*.58f,42),"BUY  ·  "+total+" G",GoldButton()))confirm=true;
            GUI.enabled=true;
            if(!canBuy) GUI.Label(new Rect(a.x,by-23,a.width,20),!hasSpace?"背包已满":Shop.Stock(item)<quantity?"库存不足":"金币不足",small);
        }
        void DrawConfirm(Rect r)
        {
            Rect modal=new Rect(r.center.x-220,r.center.y-112,440,224);GUI.color=new Color(0,0,0,.75f);GUI.DrawTexture(new Rect(0,0,Screen.width/GUI.matrix.m00,Screen.height/GUI.matrix.m11),pixel);GUI.color=Color.white;
            ArtBox(modal,"wood_panel",new Color(.2f,.12f,.07f));ArtBox(new Rect(modal.x+12,modal.y+12,modal.width-24,modal.height-24),"parchment",new Color(.91f,.81f,.62f));
            GUI.Label(new Rect(modal.x+20,modal.y+17,modal.width-40,30),"CONFIRM PURCHASE",heading);
            var item=Selected(); if(item==null){confirm=false;return;}
            ArtBox(new Rect(modal.x+26,modal.y+57,78,78),"slot_rare",new Color(.18f,.12f,.08f));Icon(new Rect(modal.x+37,modal.y+67,56,56),item.icon);
            int total=item.buyPrice*quantity;GUI.Label(new Rect(modal.x+117,modal.y+62,modal.width-138,30),quantity+" ×  "+item.itemName,title);
            GUI.Label(new Rect(modal.x+117,modal.y+95,modal.width-138,24),total+" gold",heading);
            GUI.Label(new Rect(modal.x+117,modal.y+121,modal.width-138,24),"购买后金币："+Mathf.Max(0,QuestSystem.Instance.Gold-total),small);
            GUI.Label(new Rect(modal.x+20,modal.yMax-56,150,24),"ESC  取消",small);
            if(GUI.Button(new Rect(modal.center.x-5,modal.yMax-56,100,38),"取消",button))confirm=false;
            GUI.enabled=QuestSystem.Instance.Gold>=total&&Shop.Stock(item)>=quantity&&InventorySystem.Ensure().CanAdd(item.itemName,quantity);
            if(GUI.Button(new Rect(modal.center.x+105,modal.yMax-56,125,38),"确认购买",GoldButton())){Shop.Buy(item,quantity);confirm=false;}
            GUI.enabled=true;
        }
        bool Matches(ShopItem item)=>tab==0||(int)item.category==tab-1;
        int FilteredCount(){int n=0;foreach(var i in Shop.Items)if(Matches(i))n++;return n;}
        int IndexOf(ShopItem item){for(int i=0;i<Shop.Items.Count;i++)if(Shop.Items[i]==item)return i;return 0;}
        ShopItem Selected(){if(Shop.Items.Count==0)return null;selected=Mathf.Clamp(selected,0,Shop.Items.Count-1);return Shop.Items[selected];}
        static GUIStyle GoldButton(){var style=new GUIStyle(button);style.normal.background=Load("gold_button");style.active.background=Load("gold_button");return style;}
        static void Init()
        {
            if(!pixel){pixel=new Texture2D(1,1);pixel.SetPixel(0,0,Color.white);pixel.Apply();}
            if(title!=null)return;
            var ink=new Color(.22f,.14f,.08f);heading=new GUIStyle(GUI.skin.label){fontSize=12,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft};heading.normal.textColor=new Color(.60f,.39f,.12f);
            body=new GUIStyle(GUI.skin.label){fontSize=14,wordWrap=true};body.normal.textColor=ink;
            small=new GUIStyle(GUI.skin.label){fontSize=10,alignment=TextAnchor.MiddleLeft};small.normal.textColor=new Color(.42f,.30f,.18f);
            title=new GUIStyle(GUI.skin.label){fontSize=22,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter,wordWrap=true};title.normal.textColor=ink;
            button=new GUIStyle(GUI.skin.button){fontSize=12,fontStyle=FontStyle.Bold};button.normal.background=Load("stone_button");button.hover.background=button.normal.background;button.active.background=Load("gold_button");button.normal.textColor=ink;button.border=new RectOffset(16,16,12,12);
            card=new GUIStyle(body){fontSize=10,fontStyle=FontStyle.Bold,alignment=TextAnchor.LowerCenter};
        }
        static Texture2D Load(string name){if(!Art.TryGetValue(name,out var t)){t=Resources.Load<Texture2D>("QuestUI/Art/"+name);Art[name]=t;}return t;}
        static void Icon(Rect r,string name){var t=Load(name);if(t)GUI.DrawTexture(r,t,ScaleMode.ScaleToFit);}
        static void ArtBox(Rect r,string name,Color fallback){var t=Load(name);if(t){var s=new GUIStyle();s.normal.background=t;s.border=new RectOffset(24,24,24,24);GUI.Box(r,GUIContent.none,s);}else{GUI.color=fallback;GUI.DrawTexture(r,pixel);GUI.color=Color.white;}}
    }

}




