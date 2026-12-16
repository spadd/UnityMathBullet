namespace Client
{
    public class UI_IF_PlayerResInfoView: GameView
    {
        public const string VIEW_NAME = "UI_IF_PlayerResInfo";

        public UI_IF_PlayerResInfoView () 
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