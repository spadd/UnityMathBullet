using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IdleWar
{
    public class Test2 : MonoBehaviour
    {
        public Transform StartTf;
        public GameObject Bullet1;
        public GameObject Bullet2;

        // Update is called once per frame
        void Update()
        {
            if (Input.GetKeyUp(KeyCode.A))
            {
                var instantiate = Instantiate(Bullet1, transform);
                instantiate.gameObject.SetActive(true);
                instantiate.transform.position = StartTf.position;
            }
            if (Input.GetKeyUp(KeyCode.S))
            {
                var instantiate = Instantiate(Bullet2, transform);
                instantiate.gameObject.SetActive(true);
                instantiate.transform.position = StartTf.position;
            }
        }
    }
}
