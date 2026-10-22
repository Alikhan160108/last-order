using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Все звуки игры в одном ассете: Assets/_Project/Resources/AudioLibrary.asset.
    /// Перетащи свои записи в поля этого ассета. Пустое поле = временная синтезированная
    /// заглушка из PlaceholderAudio (её нужно заменить до сдачи — см. README).
    /// </summary>
    [CreateAssetMenu(menuName = "Last Order/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("Игрок")]
        public AudioClip[] footsteps;
        public AudioClip heartbeat;
        public AudioClip eatBeans;
        public AudioClip playerHurt;

        [Header("Предметы и объекты")]
        public AudioClip pickup;
        public AudioClip page;
        public AudioClip water;
        public AudioClip key;
        public AudioClip register;
        public AudioClip lightSwitch;
        public AudioClip doorLocked;
        public AudioClip doorOpen;
        public AudioClip closetDoor;
        public AudioClip grinder;
        public AudioClip coffeeMachine;

        [Header("Монстр")]
        public AudioClip[] monsterSteps;
        public AudioClip monsterBreath;
        public AudioClip monsterGrowl;
        public AudioClip monsterAttack;
        public AudioClip monsterScream;

        [Header("Интерфейс и музыка")]
        public AudioClip uiClick;
        public AudioClip tabletOpen;
        public AudioClip tabletSwitch;
        public AudioClip jazzMusic; // уютный джаз: чистый в меню, искажённый в игре

        static AudioLibrary instance;

        static AudioLibrary I
        {
            get
            {
                if (instance == null) instance = Resources.Load<AudioLibrary>("AudioLibrary");
                if (instance == null) instance = CreateInstance<AudioLibrary>();
                return instance;
            }
        }

        static AudioClip Pick(AudioClip[] clips) =>
            clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;

        static AudioClip Or(AudioClip clip, System.Func<AudioClip> placeholder) => clip != null ? clip : placeholder();

        public static AudioClip Footstep => Or(Pick(I.footsteps), PlaceholderAudio.Footstep);
        public static AudioClip Heartbeat => Or(I.heartbeat, PlaceholderAudio.Heartbeat);
        public static AudioClip EatBeans => Or(I.eatBeans, PlaceholderAudio.Crunch);
        public static AudioClip PlayerHurt => Or(I.playerHurt, PlaceholderAudio.Hit);
        public static AudioClip Pickup => Or(I.pickup, PlaceholderAudio.Blip);
        public static AudioClip Page => Or(I.page, PlaceholderAudio.Paper);
        public static AudioClip Water => Or(I.water, PlaceholderAudio.Blip);
        public static AudioClip Key => Or(I.key, PlaceholderAudio.Jingle);
        public static AudioClip Register => Or(I.register, PlaceholderAudio.Jingle);
        public static AudioClip LightSwitch => Or(I.lightSwitch, PlaceholderAudio.Click);
        public static AudioClip DoorLocked => Or(I.doorLocked, PlaceholderAudio.Rattle);
        public static AudioClip DoorOpen => Or(I.doorOpen, PlaceholderAudio.Creak);
        public static AudioClip ClosetDoor => Or(I.closetDoor, PlaceholderAudio.Creak);
        public static AudioClip Grinder => Or(I.grinder, PlaceholderAudio.Grinder);
        public static AudioClip CoffeeMachine => Or(I.coffeeMachine, PlaceholderAudio.Hiss);
        public static AudioClip MonsterStep => Or(Pick(I.monsterSteps), PlaceholderAudio.HeavyStep);
        public static AudioClip MonsterBreath => Or(I.monsterBreath, PlaceholderAudio.Breath);
        public static AudioClip MonsterGrowl => Or(I.monsterGrowl, PlaceholderAudio.Growl);
        public static AudioClip MonsterAttack => Or(I.monsterAttack, PlaceholderAudio.Hit);
        public static AudioClip MonsterScream => Or(I.monsterScream, PlaceholderAudio.Scream);
        public static AudioClip UiClick => Or(I.uiClick, PlaceholderAudio.Click);
        public static AudioClip TabletOpen => Or(I.tabletOpen, PlaceholderAudio.Static);
        public static AudioClip TabletSwitch => Or(I.tabletSwitch, PlaceholderAudio.Static);
        public static AudioClip JazzMusic => Or(I.jazzMusic, PlaceholderAudio.JazzLoop);
    }
}
