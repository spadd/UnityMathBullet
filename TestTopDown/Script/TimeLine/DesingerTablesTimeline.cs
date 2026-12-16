using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TestTopDown
{
    
    public class DesingerTablesTimeline
    {
        public static Dictionary<string, TimelineModel> data = new Dictionary<string, TimelineModel>(){
            //发射普通子弹
            { "skill_fire", new TimelineModel("skill_fire", new TimelineNode[]{
                new TimelineNode(0.00f, "SetCasterControlState", new object[]{true, true, false}),
                new TimelineNode(0.00f, "CasterPlayAnim", new object[]{"Fire", false}),
                new TimelineNode(0.10f, "PlaySightEffectOnCaster", new object[]{"Muzzle","Effect/MuzzleFlash","",false}),
                new TimelineNode(0.10f, "FireBullet", new object[]{
                    new BulletLauncher(
                        DesingerTablesBullet.data["normal0"], null, Vector3.zero, 0, 6.0f, 10.0f
                    ), "Muzzle"
                }),
                new TimelineNode(0.50f, "SetCasterControlState", new object[]{true, true, true})
            }, 0.50f, TimelineGoTo.Null)},

            //发射氪漏氪回力标
            { "skill_cloakBoomerang", new TimelineModel("skill_cloakBoomerang", new TimelineNode[]{
                new TimelineNode(0.00f, "SetCasterControlState", new object[]{true, true, false}),
                new TimelineNode(0.00f, "CasterPlayAnim", new object[]{"Fire", false}),
                // new TimelineNode(0.10f, "PlaySightEffectOnCaster", new object[]{"Head","Effect/Heart","",false}),
                new TimelineNode(0.10f, "FireBullet", new object[]{
                    new BulletLauncher(
                        DesingerTablesBullet.data["cloakBoomerang"], null, Vector3.zero, 0, 5.0f, 10.0f, 0,
                        DesignerScriptsBullet.bulletTween["CloakBoomerangTween"],
                        DesignerScriptsBullet.targettingFunc["BulletCasterSelf"],
                        true, new Dictionary<string, object>(){{"backTime", 1.0f}}
                    ), "Muzzle"
                }),
                new TimelineNode(0.50f, "SetCasterControlState", new object[]{true, true, true})
            }, 0.50f, TimelineGoTo.Null)},

            //发射跟踪子弹
            { "skill_followfire", new TimelineModel("skill_followfire", new TimelineNode[]{
                new TimelineNode(0.00f, "SetCasterControlState", new object[]{true, true, false}),
                new TimelineNode(0.00f, "CasterPlayAnim", new object[]{"Fire", false}),
                new TimelineNode(0.10f, "PlaySightEffectOnCaster", new object[]{"Muzzle","Effect/MuzzleFlash","",false}),
                new TimelineNode(0.10f, "FireBullet", new object[]{
                    new BulletLauncher(
                        DesingerTablesBullet.data["normal0"], null, Vector3.zero, 0, 3.0f, 100.0f, 0,  
                            DesignerScriptsBullet.bulletTween["FollowingTarget"], 
                            DesignerScriptsBullet.targettingFunc["GetNearestEnemy"], false
                        ), "Muzzle"
                    }
                ),
                new TimelineNode(0.50f, "SetCasterControlState", new object[]{true, true, true})
            }, 0.50f, TimelineGoTo.Null)},
            
            // AOE
            //丢手雷
            { "skill_grenade", new TimelineModel("skill_grenade", new TimelineNode[]{
                new TimelineNode(0.00f, "SetCasterControlState", new object[]{true, true, false}),
                new TimelineNode(0.00f, "CasterPlayAnim", new object[]{"Fire", false}),
                new TimelineNode(0.10f, "FireBullet", new object[]{
                        new BulletLauncher(
                            DesingerTablesBullet.data["boomball"], null, Vector3.zero, 0, 3.0f, 2.0f, 0,  
                            DesignerScriptsBullet.bulletTween["BoomBallRolling"]
                        ), "Muzzle"
                    }
                ),
                new TimelineNode(0.50f, "SetCasterControlState", new object[]{true, true, true})
            }, 0.50f, TimelineGoTo.Null)},
            
            // buffTest
            { "skill_buffTest", new TimelineModel("skill_buffTest", new TimelineNode[]{
                
            }, 0.50f, TimelineGoTo.Null)},
            
        };
    }
}