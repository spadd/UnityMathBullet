using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Client
{
    public class TestListViewScene : MonoBehaviour
    {
        
        public ListView listView;
        public SmoothProgressBar smoothProgressBar;
        
        private Dictionary<string, GameObject> m_assetDic;
        public GameObject LsitViewItemGo;
        
        // Start is called before the first frame update
        void Start()
        {
            m_assetDic = new Dictionary<string, GameObject>();
            m_assetDic["testgo"]  = LsitViewItemGo;
        }

        // Update is called once per frame
        void Update()
        {

            if (Input.GetKeyUp(KeyCode.A))
            {
                smoothProgressBar.SetValue(Random.Range(0,1f));
            }
            
            if (Input.GetKeyUp(KeyCode.B))
            {
                
                
                ListView.FuncTab funcTab = new ListView.FuncTab();
                funcTab.ItemEnter = ItemTaskDailyEnter;
                listView.SetInitData(m_assetDic, funcTab);
                listView.FillContent(100);
            }
        
        }

        void ItemTaskDailyEnter(ListView.ListItem scrollItem)
        {
            
        }
    }
}
