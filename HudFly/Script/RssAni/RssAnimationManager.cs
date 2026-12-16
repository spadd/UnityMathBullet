using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Client
{
    public class RssAnimationManager
    {
        public static RssAnimationManager Inst = new RssAnimationManager();
        
        public List<RssAniGroup> RssAniGroups = new List<RssAniGroup>();
        
        public void RemoveAnimationGroup(RssAniGroup rssGroup)
        {
            if(RssAniGroups != null)
            {
                RssAniGroups.Remove(rssGroup);
            }
        }

        public void AddAnimaitonGroup(RssAniGroup rssGroup)
        {
            RssAniGroups.Add(rssGroup);
        }

        public void ClearData()
        {
            for (int i = 0; i < RssAniGroups.Count; i++)
            {
                RssAniGroups[i].ClearData();
            }
            RssAniGroups.Clear();
        }

        public void Update()
        {
            for(int i = RssAniGroups.Count-1;i>=0;i--)
            {
                if(RssAniGroups.Count>i)
                {
                    RssAniGroups[i].Update(Time.deltaTime);
                }
            }
        }
    }
}