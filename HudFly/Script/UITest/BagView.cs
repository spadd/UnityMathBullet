namespace Client
{
    public class BagView : GameView
    {
        public const string VIEW_NAME = "UI_Win_Bag";
        
        public BagView () 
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