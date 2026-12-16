using UnityEngine.UI;

namespace Client
{
    public class BagGiftOpenView : GameView
    {
        public const string VIEW_NAME = "UI_Win_BagGiftOpen";
        
        public BagGiftOpenView () 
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
            
        }
    }
}