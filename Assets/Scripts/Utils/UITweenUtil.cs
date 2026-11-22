using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;

namespace Utils
{
    public class UITweenUtil
    {
        public static async UniTask ScaleUpAndFadeOutAsync(
            Transform target,
            Vector3 fromScale,
            Vector3 toScale,
            float scaleTime,
            float fadeTime,
            CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            if (target == null) return;
            var image = target.GetComponent<UnityEngine.UI.Image>();
            if (image == null) return;

            var originalScale = target.localScale;
            var originalColor = image.color;
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(
                ct, target.GetCancellationTokenOnDestroy());
            var token = lifetime.Token;
            Tween scaleTween = null;
            Tween fadeTween = null;
            try
            {
                target.gameObject.SetActive(true);
                target.localScale = fromScale;
                image.color = new Color(originalColor.r, originalColor.g, originalColor.b, 1f);

                scaleTween = target.DOScale(toScale, scaleTime)
                    .SetRecyclable(false).SetLink(target.gameObject);
                await UniTask.WaitUntil(
                    () => target == null || image == null || !scaleTween.IsActive() || scaleTween.IsComplete(),
                    cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (target == null || image == null) return;

                fadeTween = image.DOFade(0f, fadeTime)
                    .SetRecyclable(false).SetLink(target.gameObject);
                await UniTask.WaitUntil(
                    () => target == null || image == null || !fadeTween.IsActive() || fadeTween.IsComplete(),
                    cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (target == null || image == null) return;
            }
            finally
            {
                // Cancellation also stops the underlying tweens, on Unity's player loop.
                scaleTween?.Kill();
                fadeTween?.Kill();
                if (target != null)
                {
                    target.gameObject.SetActive(false);
                    target.localScale = originalScale;
                }
                if (image != null) image.color = originalColor;
            }
        }
    }
}
