using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TestTopDown
{
    public class DesignerScriptsBuff
    {
        //被创建、或者已经存在的BuffObj层数发生变化
        public static Dictionary<string, BuffOnOccur> onOccurFunc = new Dictionary<string, BuffOnOccur>(){
            
        };
        //因为生命周期结束，或者层数<=0的时候，他要被移除掉之前，会执行的一个脚本
        public static Dictionary<string, BuffOnRemoved> onRemovedFunc = new Dictionary<string, BuffOnRemoved>(){
            
        };
        //“每一跳”的回调点
        public static Dictionary<string, BuffOnTick> onTickFunc = new Dictionary<string, BuffOnTick>(){
            {"BarrelDurationLose", BarrelDurationLose}
        };
        //角色释放技能的时候发生的回调
        public static Dictionary<string, BuffOnCast> onCastFunc = new Dictionary<string, BuffOnCast>(){
            
        };
        //这是技能在“命中”时候执行的一个回调点，此处的“命中”并不是最终结果的命中的意思，他更像是“碰撞到了”的意思，也就是当有一个DamageInfo的时候就有一次“命中”了
        public static Dictionary<string, BuffOnHit> onHitFunc = new Dictionary<string, BuffOnHit>(){
            
        };
        //与OnHit相呼应的是，这是受到攻击时候触发的逻辑，如果说OnHit是主动攻击的效果，那么BeHurt就是被动挨打时候的效果
        public static Dictionary<string, BuffOnBeHurt> beHurtFunc = new Dictionary<string, BuffOnBeHurt>(){
            {"OnlyTakeOneDirectDamage", OnlyTakeOneDirectDamage}
        };
        //在确定会击败对手的时候执行的回调
        public static Dictionary<string, BuffOnKill> onKillFunc = new Dictionary<string, BuffOnKill>(){
            
        };
        //在确定会被击败之后执行的回调
        public static Dictionary<string, BuffOnBeKilled> beKilledFunc = new Dictionary<string, BuffOnBeKilled>(){
            
        };
        
        ///<summary>
        ///onTick
        ///桶子每5秒对自己伤害，其实可以写一个公用的dot，不过这里表达的是，不公用也没问题
        ///</summary>
        private static void BarrelDurationLose(BuffObj buff){
            SceneVariants.CreateDamage(buff.carrier, buff.carrier, new Damage(0,1), 0, 0, new DamageInfoTag[]{DamageInfoTag.directDamage});
        }
        
        ///<summary>
        ///beHurt
        ///buff的Carrier只能受到1点直接伤害，免疫其他一切，桶子就是这样的
        ///</summary>
        private static void OnlyTakeOneDirectDamage(BuffObj buff, ref DamageInfo damageInfo, GameObject attacker){
            bool isDirectDamage = false;
            for (int i = 0; i < damageInfo.tags.Length; i++){
                if (damageInfo.tags[i] == DamageInfoTag.directDamage){
                    isDirectDamage = true;
                    break;
                }
            }
            if (isDirectDamage == true && damageInfo.DamageValue(false) > 0){
                int finalDV = 1;
                damageInfo.damage = new Damage(0, finalDV);
            }else{
                damageInfo.damage = new Damage(0);
            }
        }
     
    }
}