using UnityEngine;
using UnityEngine.UI;

namespace Client
{
    public class UI_Common_UpTipsView : GameView
    {
        public const string VIEW_NAME = "UI_Common_UpTips";

        public UI_Common_UpTipsView () 
        {
        }
        
        [HideInInspector] public PolygonImage m_img_bg_PolygonImage;
        [HideInInspector] public CanvasGroup m_img_bg_CanvasGroup;
        [HideInInspector] public Text m_lbl_message_LanguageText;
        
        private void UIFinder(GameObject obj)
        {
            this.vb = ViewBinder.Create(obj);
            this.gameObject = obj;
            
            m_img_bg_PolygonImage = FindUI<PolygonImage>(vb.transform ,"img_bg");
            m_img_bg_CanvasGroup = FindUI<CanvasGroup>(vb.transform ,"img_bg");

            m_lbl_message_LanguageText = FindUI<Text>(vb.transform ,"img_bg/lbl_message");
        }

        public override void BindSingleUI(GameObject obj) {
            UIFinder(obj);
        }
    }
}