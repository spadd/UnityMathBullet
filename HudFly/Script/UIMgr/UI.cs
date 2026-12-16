namespace Client
{
    public class UI
    {
        
    #region ViewInfo
    private static UIViewInfo s_hudView = new UIViewInfo(UIViewType.hud, UILayer.HUDLayer, UIAddMode.Stack, UICloseMode.PopWin);

    //加载界面模型
    private static UIViewInfo s_loading = new UIViewInfo(UIViewType.FullView, UILayer.LoadingLayer, UIAddMode.Stack, UICloseMode.Hide);
    private static UIViewInfo s_battleLoading = new UIViewInfo(UIViewType.FullView, UILayer.LoadingLayer, UIAddMode.Stack, UICloseMode.PopWin);
    //战斗loading
    private static UIViewInfo s_story = new UIViewInfo(UIViewType.FullView, UILayer.StoryLayer, UIAddMode.Stack, UICloseMode.PopWin);
    //全屏菜单
    private static UIViewInfo s_fullViewMenu = new UIViewInfo(UIViewType.FullView, UILayer.FullViewMenuLayer, UIAddMode.Stack, UICloseMode.Hide);
    //全屏
    private static UIViewInfo s_windowMenu = new UIViewInfo(UIViewType.FullView, UILayer.WindowMenuLayer, UIAddMode.Stack, UICloseMode.PopWin);

    //菜单
    private static UIViewInfo s_fullViewMenuClose = new UIViewInfo(UIViewType.FullView, UILayer.FullViewMenuLayer, UIAddMode.Stack, UICloseMode.PopWin);


    //聊天窗口
    private static UIViewInfo s_chatview = new UIViewInfo(UIViewType.Window, UILayer.ChatLayer, UIAddMode.Stack, UICloseMode.PopWin);

    //全屏窗口模型
    private static UIViewInfo s_fullWindow = new UIViewInfo(UIViewType.FullView, UILayer.FullViewLayer, UIAddMode.Replace, UICloseMode.PopWin);

    //弹出窗口模型
    private static UIViewInfo s_popWin = new UIViewInfo(UIViewType.Window, UILayer.WindowLayer, UIAddMode.Stack, UICloseMode.PopWin);
    //弹出窗口的弹出窗口模型
    private static UIViewInfo s_popWinPop = new UIViewInfo(UIViewType.Window, UILayer.WindowPopLayer, UIAddMode.Stack, UICloseMode.PopWin);

    //清空所有窗口模型
    private static UIViewInfo s_popAllWin = new UIViewInfo(UIViewType.Window, UILayer.WindowLayer, UIAddMode.Stack, UICloseMode.PopAll);

    //弹出窗口模型,关闭是隐藏
    private static UIViewInfo s_popWinHide = new UIViewInfo(UIViewType.Window, UILayer.WindowLayer, UIAddMode.Stack, UICloseMode.Hide);
    //弹出窗口模型,关闭是隐藏
    private static UIViewInfo s_popWinPopHide = new UIViewInfo(UIViewType.Window, UILayer.WindowPopLayer, UIAddMode.Stack, UICloseMode.Hide);
    //功能开启
    private static UIViewInfo s_systemOpen = new UIViewInfo(UIViewType.Window, UILayer.SystemOpenLayer, UIAddMode.Stack, UICloseMode.PopWin);
    //引导
    private static UIViewInfo s_guide = new UIViewInfo(UIViewType.Window, UILayer.GuideLayer, UIAddMode.Stack, UICloseMode.Hide);
    //浏览器
    private static UIViewInfo s_browserViewInfo = new UIViewInfo(UIViewType.Window,UILayer.BrowserLayer,UIAddMode.Stack,UICloseMode.PopWin);
    //角色头顶资源
    private static UIViewInfo s_playerResViewInfo = new UIViewInfo(UIViewType.Window,UILayer.WindowPopLayer,UIAddMode.Replace,UICloseMode.PopWin);
    #endregion

    #region 公共模型
    public static UIInfo s_playerResUI = new UIInfo(UI_IF_PlayerResInfoView.VIEW_NAME,typeof(UI_IF_PlayerResInfoView), s_playerResViewInfo, EnumMaskStatus.kNone);
    public static UIInfo[] s_PlayerRes = new UIInfo[1] { s_playerResUI };
    #endregion
    
    public static UIInfo s_Loading = new UIInfo("UI_IF_Loading",typeof(LoadingView),s_fullWindow,EnumMaskStatus.kNone);
    
    public static UIInfo s_mainInterface = new UIInfo(MainInterfaceView.VIEW_NAME, typeof(MainInterfaceView), s_fullWindow,   EnumMaskStatus.kNone, null, 2000);

    public static UIInfo s_bagInfo = new UIInfo(BagView.VIEW_NAME, typeof(BagView), s_popWin, EnumMaskStatus.kTouchClose);
    public static UIInfo s_bagGiftOpen = new UIInfo(BagGiftOpenView.VIEW_NAME, typeof(BagGiftOpenView), s_popWin, EnumMaskStatus.kOnlyShow);
    
    
    public static UIInfo s_Taskinfo = new UIInfo(UI_Win_QuestView.VIEW_NAME, typeof(UI_Win_QuestView), s_popWin, EnumMaskStatus.kOnlyShow, s_PlayerRes, 11000);

    }
}