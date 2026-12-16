using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IdleWar
{
    public class TowerTest : MonoBehaviour
    {
        public Transform pointRoot;
        public GameObject heroGo;
        public int currIndex;
        public float moveSpeed = 1;
        public float rotationSpeed = 100;
        
        // Start is called before the first frame update
        void Start()
        {
            currIndex = 0;
        }

        private void FixedUpdate()
        {
            if (currIndex >= pointRoot.childCount) return;
            
            
            var point = pointRoot.GetChild(currIndex);
            
            heroGo.transform.position = Vector3.MoveTowards(heroGo.transform.position,point.position,moveSpeed * Time.fixedDeltaTime);
            
            Vector3 dir = point.position - heroGo.transform.position;

            if (dir.magnitude > 0.001f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                Quaternion targetRotation = Quaternion.Euler(0, 0, angle);
                heroGo.transform.rotation = Quaternion.RotateTowards(
                    heroGo.transform.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime);
            }
            
            if (Vector3.Distance(point.position, heroGo.transform.position) < 0.1f)
            {
                currIndex++;
            }
            
        }
    }
}
