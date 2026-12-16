using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace TestTopDown
{
    public class DesingerTablesBuff
    {
        public static Dictionary<string, BuffModel> data = new Dictionary<string, BuffModel>(){
            { "ExplosionBarrel", new BuffModel("ExplosionBarrel", "爆炸的桶子用的", new string[]{"Passive"}, -1, 1, 5.0f,
                "", new object[0],  //occur
                "", new object[0],  //remove
                "BarrelDurationLose", new object[0],  //tick
                "", new object[0],  //cast
                "", new object[0],  //hit
                "OnlyTakeOneDirectDamage", new object[0],  //hurt
                "", new object[0],  //kill
                "", new object[0],  //dead
                ChaControlState.stun, null  //桶子也是被昏迷的
            )}
        };
    }
}