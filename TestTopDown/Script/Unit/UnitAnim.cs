namespace TestTopDown
{
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;

    ///<summary>
    ///动画播放的管理器，是典型的ARPG之类即时回合制使用的，用来管理当前应该播放那个动画
    ///不仅仅是角色，包括aoe、bullet等，只要需要管理播放什么动画（带有animator的gameobject）就应该用这个
    ///</summary>
    public class UnitAnim : MonoBehaviour
    {
        private Animator animator;

        ///<summary>
        ///播放的倍速，作用于每个信息的duration减少速度
        ///</summary>
        public float timeScale = 1;

        ///<summary>
        ///动画的逻辑信息
        ///key其实就是要播放的动画的key，比如“attack”等。
        ///value则是一个animInfo，取其RandomKey()的值就可以得到要播放的动画在animator中的名称（play()的参数）
        ///</summary>
        public Dictionary<string, AnimInfo> animInfo;

        //当前正在播放的动画的权重，只有权重>=这个值才会切换动画
        private AnimInfo playingAnim = null;

        //当前权重持续时间（单位秒），归0后，currentPriority归0
        private float priorityDuration = 0;

        private int currentAnimPriority
        {
            get { return playingAnim == null ? 0 : (priorityDuration <= 0 ? 0 : playingAnim.priority); }
        }

        ///<summary>
        ///正在播放的动画
        ///</summary>
        void Start()
        {
            animator = this.gameObject.GetComponent<Animator>();
        }

        void FixedUpdate()
        {
            if (!animator) animator = this.gameObject.GetComponentInChildren<Animator>(); //尝试从子级GameObject找到一个Animator

            if (!animator || animInfo == null || animInfo.Count <= 0) return;

            if (priorityDuration > 0) priorityDuration -= Time.fixedDeltaTime * timeScale;
        }

        ///<summary>
        ///申请播放某个动画，不是你申请就鸟你了，要看有什么正在播放的
        ///<param name="animName">动画的名称，对应animInfo的key</param>
        ///</summary>
        public void Play(string animName)
        {
            if (animInfo.ContainsKey(animName) == false || animator == null) return;
            if (playingAnim != null && playingAnim.key == animName) return; //已经在播放了
            AnimInfo toPlay = animInfo[animName];
            if (currentAnimPriority > toPlay.priority) return; //优先级不够不放
            SingleAnimInfo playOne = toPlay.RandomKey();
            animator.Play(playOne.animName);
            playingAnim = toPlay;
            priorityDuration = playOne.duration;
        }

        ///<summary>
        ///设置Animator为对象
        ///<param name="animator">要被这个unitAnim所管理的animator</param>
        ///</summary>
        public void SetAnimator(Animator animator)
        {
            this.animator = animator;
        }
    }

    ///<summary>
    ///单个动画的信息
    ///</summary>
    public class AnimInfo
    {
        ///<summary>
        ///这个动画的key，相当于一个id
        ///</summary>
        public string key;

        ///<summary>
        ///动画优先级，因为本质是个回合制游戏，所以播放动作有优先级高的优先播放一说。
        ///比如受伤通常就会低于攻击，因为角色很可能同时受伤和发动攻击，但是发动攻击并不会因为受伤终止，比如wow里面。
        ///</summary>
        public int priority;

        ///<summary>
        ///这个动画有哪些可能性。
        ///最常见的比如受伤动画可能有3种，但其实出哪一种没有逻辑讲究，就说明这个值有3条。
        ///但如果受伤动画是根据受到伤害数量来定的，说明有逻辑，应该有3条SingleAnimInfo，他们的key都只有1个受伤动作。
        ///key（SingleAnimInfo）是animator里面的动画信息
        ///value（uint）是权重
        ///</summary>
        public KeyValuePair<SingleAnimInfo, int>[] animations;


        public static AnimInfo Null = new AnimInfo("", null, 0);

        public AnimInfo(string key, KeyValuePair<SingleAnimInfo, int>[] animations, int priority = 0)
        {
            this.animations = animations;
            this.priority = priority;
            this.key = key;
        }


        ///<summary>
        ///随机获得一个动画信息（animator里的动画名字等）
        ///<return>动画信息</return>
        ///</summary>
        public SingleAnimInfo RandomKey()
        {
            if (animations.Length <= 0) return SingleAnimInfo.Null;

            if (animations.Length == 1) return animations[0].Key;

            int totalV = 0;
            for (int i = 0; i < animations.Length; i++)
            {
                totalV += animations[i].Value;
            }

            if (totalV <= 0) return SingleAnimInfo.Null;


            int rv = Random.Range(0, totalV);
            int rIndex = 0;
            while (rv > 0)
            {
                rv -= animations[rIndex].Value;
                rIndex += 1;
            }

            rIndex = Mathf.Min(rIndex, animations.Length - 1);
            return animations[rIndex].Key;
        }

        ///<summary>
        ///是否存在一个动画的名字动画名字（animator里的动画名字）
        ///<param name="animName">animator中动画的名字</param>
        ///<return>如果是true就存在</return>
        ///</summary>
        public bool ContainsAnim(string animName)
        {
            for (int i = 0; i < animations.Length; i++)
            {
                if (animations[i].Key.animName == animName) return true;
            }

            return false;
        }
    }

    ///<summary>
    ///单个动画信息，主要是在animator中的name，以及多久以后回到可以被改写的程度
    ///</summary>
    public struct SingleAnimInfo
    {
        ///<summary>
        ///animator中的名称
        ///</summary>
        public string animName;

        ///<summary>
        ///在多久之后权重清0，单位秒
        ///</summary>
        public float duration;

        public SingleAnimInfo(string animName, float duration = 0)
        {
            this.animName = animName;
            this.duration = duration;
        }

        public static SingleAnimInfo Null = new SingleAnimInfo("", 0);
    }
}