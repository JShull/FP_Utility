// Copyright (c) 2026 John B. Shull.
// FuzzPhyte LLC is a company associated with John B. Shull
//
// Public license: GNU GPLv3-or-later.
// Commercial/proprietary use requires a separate license from John B. Shull.
//
// See LICENSE.md.

namespace FuzzPhyte.Utility
{
    using System;
    using UnityEngine;

    public class TimerData: IComparable<TimerData>
    {
        public float time;
        public Action onFinish;

        public int CompareTo(TimerData other)
        {
            return time.CompareTo(other.time);
        }
    }
    
    /// <summary>
    /// Singleton pattern
    /// Uses a simple priority queue method to manage timers in a scene
    /// </summary>
    public class FP_Timer : MonoBehaviour,IFPTimer<TimerData>
    {
        protected static FP_Timer _instance;
        public bool DontDestroy=false;
        public static FP_Timer CCTimer { get { return _instance; } }
        protected PriorityQueue<TimerData> timers = new PriorityQueue<TimerData>();
        public virtual void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this.gameObject);
            }
            else
            {
                _instance = this;
            }
            if (DontDestroy) 
            {
                DontDestroyOnLoad(this.gameObject);
            }
        }
        
        protected virtual void Update()
        {
            while (timers.Count > 0 && timers.Peek().time <= Time.time)
            {
                TimerData timerData = timers.Dequeue();

                //Guard: timerData or callback might be null
                if(timerData == null || timerData.onFinish == null)
                {
                    continue;
                }
#if FP_VERBOSE_DIAGNOSTICS
                Debug.Log($"[FP_Timer] Timer finished for {timerData.onFinish.Method.Name}.", this);
#endif
                timerData.onFinish();
            }
        }
        
        #region Timer Methods
        /// <summary>
        /// time in seconds from sending
        /// </summary>
        /// <param name="time"></param>
        /// <param name="onFinish"></param>
        public virtual TimerData StartTimer(float time, Action onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = onFinish
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Start a timer with an Action<int> callback.
        /// </summary>
        /// <param name="time"></param>
        /// <param name="param"></param>
        /// <param name="onFinish"></param>
        public virtual TimerData StartTimer(float time, int param,Action<int> onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = () => onFinish(param)
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Start a timer with an Action<string> callback.
        /// </summary>
        /// <param name="time">Time in seconds</param>
        /// <param name="param">String parameter to pass to the callback</param>
        /// <param name="onFinish">Callback to be invoked when the timer finishes</param>
        public virtual TimerData StartTimer(float time, string param, Action<string> onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = () => onFinish(param)
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Start a timer with an Action<float> callback.
        /// </summary>
        /// <param name="time">Time in seconds</param>
        /// <param name="param">Float parameter to pass to the callback</param>
        /// <param name="onFinish">Callback to be invoked when the timer finishes</param>
        public virtual TimerData StartTimer(float time, float param, Action<float> onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = () => onFinish(param)
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Start a timer with a 'FP_Data' callback
        /// </summary>
        /// <param name="time"></param>
        /// <param name="param"></param>
        /// <param name="onFinish"></param>
        public virtual TimerData StartTimer(float time, FP_Data param, Action<FP_Data> onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = () => onFinish(param)
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Start a timer with a 'GameObject' callback
        /// </summary>
        /// <param name="time"></param>
        /// <param name="param"></param>
        /// <param name="onFinish"></param>
        public virtual TimerData StartTimer(float time, GameObject param, Action<GameObject> onFinish)
        {
            TimerData timerData = new TimerData
            {
                time = Time.time + time,
                onFinish = () => onFinish(param)
            };
            timers.Enqueue(timerData);
            return timerData;
        }
        /// <summary>
        /// Cancles a timer by handle (the TimerData returned from StartTimer)
        /// Returns true if the timer was found and removed
        /// </summary>
        /// <param name="handle"></param>
        /// <returns></returns>
        public virtual bool CancelTimer(TimerData handle)
        {
            if (handle == null) return false;
            return timers.Remove(handle);
        }
        /// <summary>
        /// Cancels all scheduled timers
        /// </summary>
        public virtual void CancelAllTimers()
        {
            timers.ResetAndClear();
        }
        /// <summary>
        /// Returns true if the timer handle is currently scheduled
        /// </summary>
        /// <param name="handle"></param>
        /// <returns></returns>
        public virtual bool IsScheduled(TimerData handle)
        {
            if(handle== null) return false;
            return timers.Contains(handle);
        }
        /// <summary>
        /// Returns remaining seconds for a scheduled timer handle
        /// if not scheduled or null, returns 0f
        /// </summary>
        /// <param name="handle"></param>
        /// <returns></returns>
        public virtual float GetRemainingSeconds(TimerData handle)
        {
            if (handle == null) return 0f;
            if (!IsScheduled(handle)) return 0f;

            return Mathf.Max(0f, handle.time - Time.time);
        }
        #endregion
    }
}
