using UnityEngine.UI;

namespace Client
{
    public class MainInterfaceView : GameView
    {
        public const string VIEW_NAME = "UI_IF_MainInterface";
        
        public MainInterfaceView () 
        {
        }
        
        public override void LoadUI(System.Action action)
        {
            ViewBinder.Create(VIEW_NAME,this,action);
        }
        public override void Start () {
            UIFinder();
        }
        public override void OnDestroy()
        {
            
        }

        private void UIFinder()
        {
            var btnBag = FindUI<Button>(vb.transform ,"btn_bag");
            btnBag.onClick.AddListener(() =>
            {
                UIManager.Inst.ShowUI(UI.s_bagInfo);
            });
            
            var btnGift = FindUI<Button>(vb.transform ,"btn_baggift");
            btnGift.onClick.AddListener(() =>
            {
                UIManager.Inst.ShowUI(UI.s_bagGiftOpen);
            });
            
            var btnQuest= FindUI<Button>(vb.transform ,"btn_quest");
            btnQuest.onClick.AddListener(() =>
            {
                UIManager.Inst.ShowUI(UI.s_Taskinfo);
            });
            
        }
    }
}