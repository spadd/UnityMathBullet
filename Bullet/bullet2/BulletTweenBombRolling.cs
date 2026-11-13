/*
 * BulletTweenBombRolling.cs —— 手雷抛滚（原 BoomBallRolling + SetBombBouncing）
 *
 * 位移部分：与原版一致，始终 return Vector3.forward，位移是匀速的；
 * 差异在「落地」这件事上 —— 原版通过 BulletState.SetMoveType 切换 fly/ground
 * 让 unitMove 换一套移动方式，组件化之后没有 unitMove，于是把落地状态暴露成
 * IsGroundContact，供挂特效/音效或其他脚本使用。
 *
 * 视觉部分：原 BouncingBallY 的分段正弦弹跳内置到本脚本，
 * 作用在子物体 visualRoot 的 localPosition.y 上，不干扰逻辑坐标。
 * 分段最高点逐段减半：h, h/2, h/4 ...
 */

using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Bomb Rolling")]
    public class BulletTweenBombRolling : BulletTweenBase
    {
        [Header("抛滚")]
        [Tooltip("第一段弹跳的最高点 米")]
        public float bounceHeight = 2.2f;

        [Tooltip("分段弹跳次数，落点按生命周期均分")]
        public int bounceCount = 3;

        [Tooltip("弹跳动画作用的子物体，留空自动取第 0 个子物体")]
        public Transform visualRoot;

        /// <summary>当前是否处于「触地」状态（落点前后一帧，以及最后一次落地之后）</summary>
        public bool IsGroundContact { get { return isGroundContact; } }

        private bool isGroundContact;
        private float[] bounceTimes;
        private Vector3 visualBaseLocalPos;

        protected override void OnLaunch()
        {
            if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
            if (visualRoot != null) visualBaseLocalPos = visualRoot.localPosition;

            BuildSchedule();
            isGroundContact = false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            bounceHeight = Mathf.Max(0f, bounceHeight);
            bounceCount = Mathf.Max(1, bounceCount);
        }

        protected override Vector3 EvaluateTween(float t)
        {
            isGroundContact = false;

            if (bounceTimes == null || bounceTimes.Length <= 0)
            {
                isGroundContact = true;
                return Vector3.forward;
            }

            if (t > bounceTimes[bounceTimes.Length - 1])
            {
                isGroundContact = true;
                return Vector3.forward;
            }

            // 落点前后一帧内算触地（原版就是这么判的）
            float tt = Time.fixedDeltaTime;
            for (int i = 0; i < bounceTimes.Length; i++)
            {
                if (bounceTimes[i] - tt <= t && t <= bounceTimes[i] + tt)
                {
                    isGroundContact = true;
                    break;
                }
            }
            return Vector3.forward;
        }

        protected override void Tick(float dt)
        {
            base.Tick(dt);
            UpdateBounceVisual();
        }

        /// <summary>原 SetBombBouncing：落点按生命周期均分（原版硬编码 3/6、5/6、1-0.001）</summary>
        private void BuildSchedule()
        {
            int n = Mathf.Max(1, bounceCount);
            bounceTimes = new float[n];

            for (int i = 0; i < n; i++)
            {
                float at = duration * (i + 1) / n;
                bounceTimes[i] = (i == n - 1) ? at - 0.001f : at;
            }
        }

        private void UpdateBounceVisual()
        {
            if (!isLaunched) return;
            if (bounceTimes == null || bounceTimes.Length == 0) return;
            if (visualRoot == null || visualRoot == transform) return;

            Vector3 p = visualBaseLocalPos;
            p.y += EvaluateBounceY(timeElapsed);
            visualRoot.localPosition = p;
        }

        /// <summary>原 BouncingBallY：分段正弦，每段最高点减半</summary>
        private float EvaluateBounceY(float t)
        {
            float start = 0f;
            for (int i = 0; i < bounceTimes.Length; i++)
            {
                float end = bounceTimes[i];
                if (t <= end)
                {
                    float seg = Mathf.Max(0.001f, end - start);
                    float p = Mathf.Clamp01((t - start) / seg);
                    return Mathf.Sin(p * Mathf.PI) * (bounceHeight / Mathf.Pow(2f, i));
                }
                start = end;
            }
            return 0f;
        }
    }
}
