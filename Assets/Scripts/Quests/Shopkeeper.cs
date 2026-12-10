using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FantasyKingdom.Quests
{
    public sealed class Shopkeeper : MonoBehaviour
    {
        [SerializeField] float interactionRange=3f;
        Transform player;
        void Update()
        {
            if(QuestJournal.IsAnyModalOpen || FantasyKingdom.Saving.SavePoint.Nearest())return;
            if(!player){var p=GameObject.FindGameObjectWithTag("Player");if(p)player=p.transform;}
            if(!player||Vector3.Distance(player.position,transform.position)>interactionRange)return;
            bool interact=false;
#if ENABLE_INPUT_SYSTEM
            var keyboard=Keyboard.current;interact=keyboard!=null&&keyboard.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            interact=Input.GetKeyDown(KeyCode.E);
#endif
            if(interact)ShopUI.Open();
        }
        void OnGUI()
        {
            if(QuestJournal.IsAnyModalOpen || FantasyKingdom.Saving.SavePoint.Nearest() || !player||Vector3.Distance(player.position,transform.position)>interactionRange)return;
            var style=new GUIStyle(GUI.skin.box){fontSize=14,alignment=TextAnchor.MiddleCenter};
            GUI.Box(new Rect(Screen.width*.5f-115,Screen.height*.72f,230,36),"[E]  与商人交易",style);
        }
    }

}
