using System;
using System.Collections.Generic;
using UnityEngine;

namespace Client
{

    public class RS
    {
        public const string Tip_Up = "UI_Common_UpTips";
    }

    public class Tip
    {
        public enum TipStyle
        {
            Top,
            Middle,
            City,
            AllianceHelp,
            Other,
        }

        public enum AllianceHelpType
        {
            Self,
            Other
        }
        
        //单次播放持续时间
        public static float ShowTime = 2f;
        //连续播放的持续时间
        public static float QuickShowTime = 1f;
        
        public string text;
        public TipStyle style;
        public GameObject go;
        
        public static Tip CreateTip(string text, TipStyle style = TipStyle.Top)
        {
            Tip tip = new Tip();
            tip.text = text;
            tip.style = style;
            return tip;
        }
        
        public Tip Show()
        {
            TipManager.Instance.Enqueue(this);
            return this;
        }
    }

    public class TipManager
    {
        public static TipManager Instance = new TipManager();
        
        private Dictionary<string, GameObject> m_tipAssets = new Dictionary<string, GameObject>();
        
        private Queue<Tip> m_topTips = new Queue<Tip>();
        private bool isDequeueTop = false;
        
        private Transform tipLayer;

        private Timer m_lastTipTimer;
        private Tip m_showingTip;   //表现中tip 
        private Tip m_replaceingTip;//替换中tip
        
        public void Enqueue(Tip tip)
        {
            switch (tip.style)
            {
                case Tip.TipStyle.Top:
                    m_topTips.Enqueue(tip);
                    InitAsset(RS.Tip_Up, OnTopAssetLoad);
                    break;
                default: break;
            }
        }
        
        private void OnTopAssetLoad()
        {
            if (isDequeueTop)
            {
                return;
            }
            if (m_replaceingTip != null)
            {
                return;
            }
            TopDequeue();
        }
        
        private void InitAsset(string assetName,Action callBack)
        {
            if(tipLayer==null)
            {
                tipLayer =UIManager.Inst.GetUILayer((int)UILayer.TipLayer).Find("pl_tip");
            }
            if(!m_tipAssets.ContainsKey(assetName))
            {
                CoreUtils.assetService.LoadAssetAsync<GameObject>(assetName, (asset) =>
                {
                    m_tipAssets[assetName] = asset as GameObject;
                    callBack();
                });
            }
            else
            {
                callBack();
            }
        }

        private void TopDequeue()
        {
            if (m_topTips.Count > 0)
            {
                Tip tip = m_topTips.Dequeue();
                GameObject go = null;
                
                {
                    if (!m_tipAssets.ContainsKey(RS.Tip_Up))
                    {
                        Debug.LogErrorFormat("TopDequeue not find:{0}", RS.Tip_Up);
                        return;
                    }
                    go = CoreUtils.assetService.Instantiate(m_tipAssets[RS.Tip_Up]);
                    UI_Common_UpTipsView tipView = go.GetComponent<ViewBinder>().AddHotFixViewComponent(new UI_Common_UpTipsView()) as UI_Common_UpTipsView;
                    tipView.BindSingleUI(go);
                    tipView.m_lbl_message_LanguageText.text = tip.text;
                    tipView.m_img_bg_PolygonImage.rectTransform.sizeDelta = new Vector2(tipView.m_lbl_message_LanguageText.preferredWidth + 50, tipView.m_img_bg_PolygonImage.rectTransform.sizeDelta.y);
                }
                isDequeueTop = true;
                go.transform.SetParent(tipLayer);
                go.transform.localScale = Vector3.one;
                tip.go = go;
                CancelWaitTimer();
                ReplaceTopTip();
                m_showingTip = tip;
                Timer.Register(Tip.QuickShowTime, () =>
                {
                    OnQueueComplete2();
                });
            }
        }
        
        private void ReplaceTopTip()
        {
            if (m_showingTip!=null && m_showingTip.go != null)
            {
                m_replaceingTip = m_showingTip;

                AutoPlayAndDestroyTip component = m_replaceingTip.go.GetComponent<AutoPlayAndDestroyTip>();
                if (component != null)
                {
                    float length = component.PlayChangeAni();
                    Timer.Register(length, () => {

                        m_replaceingTip = null;
                        OnTopAssetLoad();
                    });
                }
                else
                {
                    GameObject.DestroyImmediate(m_replaceingTip.go);
                    m_replaceingTip = null;
                }
            }
            m_showingTip = null;
        }

        private void OnQueueComplete2()
        {
            isDequeueTop = false;
            int count = m_topTips.Count;
            if (m_topTips.Count > 0) //如果有待显示的tip 且替换tip不存在 则顶替当前tip
            {
                if (m_replaceingTip == null)
                {
                    ReplaceTopTip();
                    TopDequeue();
                }
            }
            else //只有一个tip 则需要等待一段时间再移除
            {
                CancelWaitTimer();
                m_lastTipTimer = Timer.Register(Tip.ShowTime, () =>
                {
                    m_lastTipTimer = null;

                    if (m_showingTip !=null && m_showingTip.go != null)
                    {
                        AutoPlayAndDestroyTip component = m_showingTip.go.GetComponent<AutoPlayAndDestroyTip>();
                        if (component != null)
                        {
                            component.PlayEndAni();
                        }
                        else
                        {
                            GameObject.DestroyImmediate(m_showingTip.go);
                        }
                    }
                    m_showingTip = null;

                    OnTopAssetLoad();
                });
            }
        }
        
        private void CancelWaitTimer()
        {
            if (m_lastTipTimer != null)
            {
                m_lastTipTimer.Cancel();
                m_lastTipTimer = null;
            }
        }
        
    }
}