using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace JH
{
    /// <summary>
    ///  折线图数据类,数据点类型为 Vector2
    /// </summary>
    public class Vector2LineChart : FixedBasicChart<Vector2>
    {
        /// <summary>
        ///  去重比较器,X值相等即认为是相同点
        /// </summary>
        protected override IEqualityComparer<Vector2> Comparer => Vector2ComparerByX.Comparer;

        private CancellationTokenSource _renderLifetime;
        private bool _renderQueued;

        protected virtual void OnEnable()
        {
            if (!Application.isPlaying) return;

            _renderLifetime = new CancellationTokenSource();
            Refresh();
        }

        protected virtual void OnDisable()
        {
            _renderLifetime?.Cancel();
            _renderLifetime?.Dispose();
            _renderLifetime = null;
            _renderQueued = false;
        }

        protected override void RefreshRenderers()
        {
            if (!Application.isPlaying)
            {
                base.RefreshRenderers();
                return;
            }

            if (_renderLifetime == null || _renderQueued) return;

            _renderQueued = true;
            RefreshRenderersAsync(_renderLifetime.Token).Forget();
        }

        private async UniTask RefreshRenderersAsync(CancellationToken cancellationToken)
        {
            // 在 Update 后、Canvas 重建前，按优先级刷新一次并读取最新数据。
            if (await UniTask.Yield(PlayerLoopTiming.PreLateUpdate, cancellationToken).SuppressCancellationThrow())
                return;

            _renderQueued = false;
            base.RefreshRenderers();
        }
    }
}
