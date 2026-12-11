using UnityEngine;

namespace LastOrder
{
    public class StageGroup : MonoBehaviour
    {
        [SerializeField] GameStage minStage = GameStage.Night2;
        [SerializeField] GameStage maxStage = GameStage.Finale;
        [SerializeField] GameObject target;

        public static bool Visible(GameStage stage, GameStage min, GameStage max) => stage >= min && stage <= max;

        void Awake() => Refresh();

        void Update() => Refresh();

        void Refresh()
        {
            if (target == null) return;
            bool on = Visible(GameSession.Stage, minStage, maxStage);
            if (target.activeSelf != on) target.SetActive(on);
        }
    }
}
