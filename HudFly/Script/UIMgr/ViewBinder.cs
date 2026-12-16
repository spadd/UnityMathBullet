/////////////////////////////////////////////////////////////////////////////////
// @desc 视图绑定中介
// @copyright ©2018 iGG
// @release 2018年3月30日 星期五
// @author BobWong
// @mail 15959187562@qq.com
/////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace Client {

	public class ViewBinder : MonoBehaviour {

		/// <summary>
		/// 动画播放完成回调
		/// </summary>
		public System.Action openAniEndCallback;
		/// <summary>
		/// 窗口关闭回调,有时候需要在下次打开的时候恢复现场
		/// </summary>
		public System.Action onWinCloseCallback;
		/// <summary>
		/// 窗口取得焦点回调
		/// </summary>
		public System.Action onWinFocusCallback;
		/// <summary>
		/// 预加载完成你回调
		/// </summary>
		public System.Action onPrewarmCallback;
        /// <summary>
        /// 按返回键回调
        /// </summary>
        public System.Func<bool> onMenuBackCallback;
        /// <summary>
        /// 窗口表现完关闭动画后回调
        /// </summary>
        public System.Action onCloseAnimatorCallback;
        /// <summary>
        /// 是否正处于关闭动画表现中
        /// </summary>
        public bool IsAniCloseing = false;

        private bool m_hasSortingOrder = false;
	    public bool HasSortingOrder
	    {
	        get { return m_hasSortingOrder; }
	    }
		private int m_sortingOrder = 0;
	    public int SortingOrder
	    {
	        get
	        {
	            return m_sortingOrder;
	        }
	    }

		private UILayer m_layer;

		public void SetSortingArg(UILayer layer,bool hasSortingOrder,int sortingOrder) {
			m_hasSortingOrder = hasSortingOrder;
			m_sortingOrder = sortingOrder;
			m_layer = layer;
		}

        public void Start()
        {
        }

        /// <summary>
        /// 窗口被关闭
        /// </summary>
        public void OnWinClose()
		{
			if (onWinCloseCallback != null)
			{
				onWinCloseCallback();
			}
		}

		/// <summary>
		/// 窗口得到焦点
		/// </summary>
		public void OnWinFocus()
		{
			if (onWinFocusCallback != null)
			{
				onWinFocusCallback();
			}
		}

		/// <summary>
		/// 窗口被预加载
		/// </summary>
		public void OnWinPrewarm()
		{
			if (onPrewarmCallback != null)
			{
				onPrewarmCallback();
			}
		}

		/// <summary>
		/// 被销毁
		/// </summary>
		protected void OnDestroy()
		{
			for (int i = 0; i < m_hotfixViewComps.Count; i++)
			{
				if (m_hotfixViewComps[i] != null && m_hotfixViewComps[i].gameObject != null)
				m_hotfixViewComps[i].gameObject = null;
			}
			m_hotfixViewComps.Clear();
		}

		/// <summary>
		/// 创建具体Go实例
		/// </summary>
		/// <param name="abName">bundle名字</param>
		/// <param name="realName">asset名字</param>
		/// <returns></returns>
		public static void Create(string assetName,GameView view,Action cbAction)
		{
			var prefab = Resources.Load<GameObject>(assetName);
			GameObject go = Instantiate(prefab) as GameObject;
			var vb = go.GetComponent<ViewBinder>();
			if (vb == null)
			{
				vb = go.AddComponent<ViewBinder>();
			}
			vb.enabled = true;

			view.vb = vb;
			view.gameObject = go;

			if (cbAction!=null)
			{
				cbAction();
			}
		}

		public static ViewBinder Create(GameObject go)
		{
			var vb = go.GetComponent<ViewBinder>();
			if (vb == null)
			{
				vb = go.AddComponent<ViewBinder>();
			}
			vb.enabled = true;
			return vb;
		}


		/// <summary>
		/// 执行默认动画
		/// </summary>
		public void RunDefaultAni()
		{
            if (openAniEndCallback != null)
            {
                openAniEndCallback();
            }
        }

        /// <summary>
        /// 热更View组件
        /// </summary>
        /// <returns></returns>
        private List<GameView> m_hotfixViewComps = new List<GameView>();

		/// <summary>
		/// 添加热更View组件
		/// </summary>
		/// <param name="gameView"></param>
		/// <returns></returns>
		public GameView AddHotFixViewComponent(GameView gameView)
		{
			m_hotfixViewComps.Add(gameView);
			return gameView;
		}

		/// <summary>
		/// 移除热更View组件
		/// </summary>
		/// <param name="entity"></param>
		public void RemoveHotFixViewComponent(GameView entity)
		{
			if (m_hotfixViewComps.Contains(entity))
			{
				m_hotfixViewComps.Remove(entity);
			}
		}

		/// <summary>
		/// 获取热更View组件
		/// </summary>
		/// <param name="gameView"></param>
		/// <returns></returns>
		public GameView GetHotFixViewComponent(Type gameView)
		{
			string compRealName = string.Empty;
			int lastDotIndex = -1;
			for (int i = 0; i < m_hotfixViewComps.Count; i++)
			{
				compRealName = m_hotfixViewComps[i].ToString();
				lastDotIndex = compRealName.LastIndexOf('.');
				if (lastDotIndex > 0)
				{
					compRealName = compRealName.Substring(lastDotIndex + 1);
				}
				if (compRealName == gameView.Name)
				{
					return m_hotfixViewComps[i] as GameView;
				}
			}
			return null;
		}

        public void CloseAnimatorCallback()
        {
            if (onCloseAnimatorCallback != null)
            {
                onCloseAnimatorCallback();
            }
            IsAniCloseing = false;
        }

        /// <summary>
        /// 按了返回键
        /// </summary>
        public bool OnMenuBack()
        {
            if (onMenuBackCallback != null)
            {
                return onMenuBackCallback();
            }
            return false;
        }
    }
}
