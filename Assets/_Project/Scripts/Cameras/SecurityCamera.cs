using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Камера наблюдения в комнате. Рендерит картинку только когда выбрана на планшете —
    /// так одновременно работает не больше одной дополнительной камеры.
    /// Видит всё, включая монстра (слой CCTVOnly) и тело Саши (слой PlayerBody).
    /// </summary>
    public class SecurityCamera : MonoBehaviour
    {
        /// <summary>Комнаты по номерам камер (условная карта: 1–6 зал, 7–9 подвал).</summary>
        static readonly string[] RoomNames =
        {
            "ВХОД", "ЗАЛ", "БАР", "КУХНЯ", "КОРИДОР", "ПОДСОБКА",
            "ЛЕСТНИЦА", "ОБЖАРОЧНАЯ", "КОТЕЛЬНАЯ"
        };

        public static readonly List<SecurityCamera> All = new List<SecurityCamera>();

        [SerializeField, Range(1, 9)] int number = 1;
        [SerializeField] Camera cctvCamera;
        [SerializeField] float sweepAngle = 15f;  // камера медленно поворачивается туда-обратно
        [SerializeField] float sweepSpeed = 0.25f;

        float baseYaw;

        public int Number => number;

        public static string RoomName(int number) =>
            number >= 1 && number <= RoomNames.Length ? RoomNames[number - 1] : "???";

        void Awake()
        {
            baseYaw = transform.localEulerAngles.y;
            cctvCamera.enabled = false;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void SetLive(RenderTexture target, bool live)
        {
            cctvCamera.targetTexture = target;
            cctvCamera.enabled = live;
        }

        void Update()
        {
            Vector3 e = transform.localEulerAngles;
            e.y = baseYaw + Mathf.Sin(Time.time * sweepSpeed) * sweepAngle;
            transform.localEulerAngles = e;
        }
    }
}
