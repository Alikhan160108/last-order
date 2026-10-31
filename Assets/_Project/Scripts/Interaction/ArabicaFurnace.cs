using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class ArabicaFurnace : Interactable
    {
        [SerializeField] string requiredLabel = "base_label6";
        [SerializeField] float burnSeconds = 4f;
        [SerializeField] float noiseRadius = 20f;
        [SerializeField] GameObject sackPile;
        [SerializeField] Light fireLight;
        [SerializeField] AudioSource fireSource;

        bool burning;

        void Start()
        {
            if (GameSession.ArabicaBurned && sackPile != null) sackPile.SetActive(false);
        }

        public override bool CanInteract(PlayerInteractor player) => !burning && !GameSession.ArabicaBurned;

        public override string GetPrompt(PlayerInteractor player) =>
            GameSession.Has(requiredLabel)
                ? "Сжечь мешки «Чёрной арабики» (громко!)"
                : "Заглянуть в топку";

        public override void Interact(PlayerInteractor player)
        {
            if (!GameSession.Has(requiredLabel))
            {
                Hud.Instance?.ShowMessage("Огонь гудит ровно, как сердце.\nРядом свалены мешки «Чёрной арабики».", 3f);
                return;
            }
            StartCoroutine(Burn());
        }

        IEnumerator Burn()
        {
            burning = true;
            if (fireSource != null) fireSource.PlayLoop(AudioLibrary.FireRoar);
            float baseIntensity = fireLight != null ? fireLight.intensity : 0f;
            float nextNoise = 0f;
            for (float t = 0f; t < burnSeconds; t += Time.deltaTime)
            {
                if (fireLight != null) fireLight.intensity = baseIntensity * (2.5f + Mathf.Sin(t * 25f));
                nextNoise -= Time.deltaTime;
                if (nextNoise <= 0f)
                {
                    nextNoise = 1f;
                    NoiseSystem.Emit(transform.position, noiseRadius, false, NoiseKind.Object);
                }
                Hud.Instance?.ShowMessage($"Мешки горят... {Mathf.RoundToInt(t / burnSeconds * 100f)}%", 0.2f);
                yield return null;
            }
            if (fireSource != null) fireSource.Stop();
            if (fireLight != null) fireLight.intensity = baseIntensity * 1.5f;
            if (sackPile != null) sackPile.SetActive(false);

            GameSession.ArabicaBurned = true;
            GameSession.Beans = 0;
            burning = false;
            Hud.Instance?.ShowMessage("Сорок мешков — в пепел. Твои зёрна тоже.\nВ подвале пахнет гарью, а не арабикой.", 5f);
        }
    }
}
