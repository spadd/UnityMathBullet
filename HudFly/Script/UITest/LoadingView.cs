using UnityEngine;
using UnityEngine.UI;

namespace Client
{
    public class LoadingView : GameView
    {
        public const string VIEW_NAME = "UI_IF_Loading";
        
        public LoadingView () 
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
            Debug.Log($"{VIEW_NAME} UIFinder");
            
            var btn = FindUI<Button>(vb.transform ,"btn_main");
            btn.onClick.AddListener(() =>
            {
                UIManager.Inst.ShowUI(UI.s_mainInterface);
            });
        }

    }
}