using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    public class ChapterCard : MonoBehaviour
    {
        public static ChapterCard Instance { get; private set; }

        [SerializeField] CanvasGroup group;
        [SerializeField] Text chapterText;
        [SerializeField] Text titleText;
        [SerializeField] float fadeSeconds = 0.8f;
        [SerializeField] float holdSeconds = 2.4f;

        void Awake()
        {
            Instance = this;
            group.alpha = 0f;
        }

        public void Show(string chapter, string title)
        {
            StopAllCoroutines();
            chapterText.text = chapter;
            titleText.text = title;
            StartCoroutine(Fade());
        }

        IEnumerator Fade()
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = t / fadeSeconds;
                yield return null;
            }
            group.alpha = 1f;
            yield return new WaitForSecondsRealtime(holdSeconds);
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / fadeSeconds;
                yield return null;
            }
            group.alpha = 0f;
        }
    }
}
