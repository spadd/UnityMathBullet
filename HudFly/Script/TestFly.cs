using System;
using System.Collections;
using System.Collections.Generic;
using Client;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace IdleWar
{
    public class TestFly : MonoBehaviour
    {
        public GameObject FlyGO;
        public Transform  FlyStartTf;

        public Text  CurrencyText;
        public Transform  CurrencyIconTf;
        public Transform  CurrencyRootTf;
        
        
        public Canvas TipLayer;
        public Camera UICamera;
        
        //正在飘飞的货币动画
        public static int IsPlayingGoldEffect = 0;
        
        private long m_lastGold;
        private long m_orgGold = 10000;
        private Sequence m_goldSequence;

        private int m_flyCount;
        
        // Start is called before the first frame update
        void Start()
        {
            CurrencyText.text = $"{m_orgGold}";
            m_lastGold = m_orgGold;
        }

        // Update is called once per frame
        void Update()
        {

            if (Input.GetKeyDown(KeyCode.A))
            {
                // FlyStartTf.DOLocalMove(new Vector3(Random.Range(-50,50),Random.Range(-50,100),0), 0);
                m_flyCount += 1;
                int range = Random.Range(-100, 100);
                m_orgGold += range;
                Debug.Log($"Fly Count:{m_flyCount} 开始 range={range} m_orgGold={m_orgGold}");
                FlyUICurrency(FlyStartTf.position,CurrencyIconTf.position, () =>
                {
                    Debug.Log($"Fly Count:{m_flyCount} 完成 range={range} m_orgGold={m_orgGold}");
                });
                
            }
            RssAnimationManager.Inst.Update();
        }

        public void FlyUICurrency(Vector3 startPos, Vector3 endPos, Action callBack = null,
            bool uiPos = false,
            bool worldPos = true)
        {
            int flyItemNum = 10;
            float time1 = 500 / 1000f;
            float time2 = 500 / 1000f;
            float scale1 = 1000 / 1000f;
            float scale2 = 1000 / 1000f;
            
            List<GameObject> targets = new List<GameObject>();
            for (int i = 0; i < flyItemNum; i++)
            {
                GameObject go = Instantiate(FlyGO,TipLayer.transform);
                targets.Add(go);
            }

            if (!uiPos)
            {
                if (worldPos)
                {
                    var startVec = GetUIPos(startPos);
                    var endVec = GetUIPos(endPos);
                    startPos.Set(startVec.x, startVec.y, 0);
                    endPos.Set(endVec.x, endVec.y, 0);
                }
                else
                {
                    var startVec = GetUIPosFromScreen(startPos);
                    var endVec = GetUIPosFromScreen(endPos);
                    startPos.Set(startVec.x, startVec.y, 0);
                    endPos.Set(endVec.x, endVec.y, 0);
                }
            }

            IsPlayingGoldEffect++;
            
            RssAniGroup rss = RssAniGroup.Register(startPos, endPos).SetScale2D(scale1, scale2).SetAniTime(time1, time2)
                .SetStartReachCallback(() =>
                {
                    CurrencyPopAniParam(true);
                })
                .SetAniDoneCallBack(() =>
                {
                    IsPlayingGoldEffect--;
                    CurrencyPopAniParam(false);
                    FlyUpdatePlayerCurrency();
                    callBack?.Invoke();
                }).SetAniGameObjects(targets.ToArray());
            
        }

        void CurrencyPopAniParam(bool play)
        {
            if (play)
            {
                CurrencyRootTf.DOScale(1.1f, 0.2f).SetId(CurrencyRootTf);
            }
            else
            {
                DOTween.Kill(CurrencyRootTf);
                CurrencyRootTf.localScale = Vector3.one;
            }
            
        }

        void FlyUpdatePlayerCurrency()
        {
            if (IsPlayingGoldEffect > 0)
            {
                return;
            }

            IsPlayingGoldEffect = 0;
            SetSequence(m_goldSequence, CurrencyText, m_orgGold, m_lastGold, false);
            m_lastGold = m_orgGold;
        }

        private void SetSequence(Sequence sequence, Text text, long currentCurrency, long lastCurrency,
            bool forceUpdate, int currType = 1)
        {
            if (sequence != null)
            {
                sequence.Kill();
                sequence = null;
            }
            int cType = currType;
            long diff = currentCurrency - lastCurrency;
            bool changeColor = diff < 0 && !forceUpdate;
            sequence = DOTween.Sequence();
            for (int i = 0; i < 10; i++)
            {
                long floatNum = lastCurrency + i * diff / 20;
                sequence.AppendInterval(0.06f);
                sequence.AppendCallback(() =>
                {
                    ChangeTextAndColor(text, floatNum, changeColor, forceUpdate, cType);
                });
            }
            sequence.AppendCallback(() =>
            {
                ChangeTextAndColor(text, lastCurrency + diff, false, forceUpdate, cType);
            });
            sequence.Play().SetEase(Ease.OutCirc);
        }
        
        private void ChangeTextAndColor(Text text, long num, bool changeColor,bool playPopAni = false, int currType = 1)
        {
            if (text == null || text.gameObject == null)
            {
                return;
            }
            if (currType == 99)
            {
                //Debug.LogError("update denar:" + num);
            }
            text.text = $"{num}";
            Color color = changeColor ? Color.red : Color.white;
            if(text.color!=color)
            {
                text.color = color;
            }
        }

        private Vector2 GetUIPos(Vector3 worldPos)
        {
            Vector2 pos;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(TipLayer.transform as RectTransform, UICamera.WorldToScreenPoint(worldPos), UICamera, out pos);
            return pos;
        }

        private Vector2 GetUIPosFromScreen(Vector2 screenPos)
        {
            Vector2 pos;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(TipLayer.transform as RectTransform, screenPos, UICamera, out pos);
            return pos;
        }
        
        
    }
}
