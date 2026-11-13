/*
 * BulletTweenParabola.cs —— 单段抛物线（炮弹 / 投掷物）
 *
 * 和 BulletTweenBombRolling 同一套约定：逻辑坐标只做水平匀速运动，
 * 高度由子物体 visualRoot 的 localPosition.y 表现，不参与逻辑平面。
 *
 * 高度曲线：
 *     u = t / airTime
 *     y = 4 · peakHeight · u · (1 - u)
 * 顶点在 airTime/2 处，高度 = peakHeight，落地时 y = 0。
 * 等价于「初速 vy = 4·peakHeight/airTime、重力 g = 8·peakHeight/airTime²」的真抛物线。
 *
 * 与 BombRolling 的区别：
 *     BombRolling  多次触地，峰值逐段减半（手雷跳动、滚停）
 *     Parabola     只落地一次，单段弧线（炮弹、石子、投掷物）
 *
 * 射程 = speed × airTime，落点由这两个参数决定；落地后可以立即结束
 * （expireOnLand = true，适合落地爆炸），也可以贴地滑行到 duration 结束。
 */

using System;
using UnityEngine;

namespace AI2.BulletSystem
{
    [AddComponentMenu("Bullet/Tween/Parabola")]
    public class BulletTweenParabola : BulletTweenBase
    {
        [Header("抛物线")]
        [Tooltip("弧顶高度 米")]
        public float peakHeight = 2.2f;

        [Tooltip("滞空时间 秒；<= 0 表示直接用 duration")]
        public float airTime = 0f;

        [Tooltip("高度表现的子物体，留空自动取第 0 个子物体")]
        public Transform visualRoot;

        [Tooltip("落地即结束（适合落地爆炸）；关闭则贴地滑行到 duration 结束")]
        public bool expireOnLand = false;

        /// <summary>是否已经落地（airTime 之后恒为 true）</summary>
        public bool IsLanded { get { return landed; } }

        /// <summary>第一次落地时触发一次</summary>
        public event Action<BulletTweenParabola> Landed;

        private bool landed;
        private Vector3 visualBaseLocalPos;

        /// <summary>实际使用的滞空时间</summary>
        public float EffectiveAirTime
        {
            get { return airTime > 0.01f ? airTime : Mathf.Max(0.01f, duration); }
        }

        protected override void OnLaunch()
        {
            if (visualRoot == null && transform.childCount > 0) visualRoot = transform.GetChild(0);
            if (visualRoot != null) visualBaseLocalPos = visualRoot.localPosition;

            landed = false;
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            peakHeight = Mathf.Max(0f, peakHeight);
        }

        /// <summary>水平方向永远是匀速，弧线全部交给高度</summary>
        protected override Vector3 EvaluateTween(float t)
        {
            return Vector3.forward;
        }

        protected override void Tick(float dt)
        {
            // 先预测本帧是否会落地，这样 airTime == duration 时落地事件也不会被
            // 基类的到期逻辑抢先吞掉
            bool landsThisFrame = !landed && (timeElapsed + dt >= EffectiveAirTime);

            base.Tick(dt);

            if (landsThisFrame)
            {
                landed = true;
                UpdateHeightVisual(); // 归零到地面
                if (Landed != null) Landed(this);
                if (expireOnLand && isLaunched) Expire();
                return;
            }

            if (isLaunched) UpdateHeightVisual();
        }

        /// <summary>当前时间点的高度偏移</summary>
        public float EvaluateHeight(float t)
        {
            float total = EffectiveAirTime;
            if (total <= 0f) return 0f;

            float u = Mathf.Clamp01(t / total);
            return 4f * peakHeight * u * (1f - u);
        }

        private void UpdateHeightVisual()
        {
            if (visualRoot == null || visualRoot == transform) return;

            Vector3 p = visualBaseLocalPos;
            p.y += EvaluateHeight(timeElapsed);
            visualRoot.localPosition = p;
        }
    }
}
