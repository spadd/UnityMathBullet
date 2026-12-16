using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TestTopDown
{
    public class SimpleAI:MonoBehaviour
    {
        private ChaState chaState;
        private float moveDegree;
        private float toNextRotate = 2.0f;
        
        void Start() {
            chaState = this.gameObject.GetComponent<ChaState>();
            moveDegree = this.transform.rotation.eulerAngles.y;   
        }
        
        private void FixedUpdate() {
            if (!chaState || chaState.dead == true) return;

            float timePassed = Time.fixedDeltaTime;

            Vector3 faceVec = (SceneVariants.MainActor().transform.position - this.transform.position);
            float rotateTo = Mathf.Atan2(faceVec.x, faceVec.z) * 180.00f / Mathf.PI;
            toNextRotate -= timePassed;
            if (toNextRotate <= 0) {
                moveDegree += Random.Range(-90.00f, 90.00f);
                toNextRotate = Random.Range(1.60f, 3.20f);
            }
            chaState.OrderRotateTo(rotateTo);
            float rRadius = moveDegree * Mathf.PI / 180;

            float mSpd = chaState.moveSpeed;
            Vector3 mInfo = new Vector3(
                Mathf.Sin(rRadius) * mSpd,
                0,
                Mathf.Cos(rRadius) * mSpd
            );
            chaState.OrderMove(mInfo);

        }
    }
}