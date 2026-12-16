using System.Collections;
using System.Collections.Generic;
using Client;
using UnityEngine;

namespace IdleWar
{
    public class TestUIMgr : MonoBehaviour
    {
        // Start is called before the first frame update
        void Start()
        {
        
        }

        // Update is called once per frame
        void Update()
        {
            if (Input.GetKeyUp(KeyCode.A))
            {
                UIManager.Inst.ShowUI(UI.s_Loading);
            }

            if (Input.GetKeyUp(KeyCode.B))
            {
                Tip.CreateTip($"Test Tip = {Random.Range(0,10000)}").Show();
            }
        }
    }
}
