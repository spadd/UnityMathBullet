namespace Client
{
    public class UI_Win_QuestView: GameView
    {
        public const string VIEW_NAME = "UI_Win_Quest";

        public UI_Win_QuestView () 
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