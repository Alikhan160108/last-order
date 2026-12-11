using UnityEngine;

namespace LastOrder
{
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
        public AudioClip phoneRing;
        public AudioClip fireRoar;
        public AudioClip dishes;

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
        public AudioClip jazzMusic;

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

        public static AudioClip Footstep => Pick(I.footsteps);
        public static AudioClip Heartbeat => I.heartbeat;
        public static AudioClip EatBeans => I.eatBeans;
        public static AudioClip PlayerHurt => I.playerHurt;
        public static AudioClip Pickup => I.pickup;
        public static AudioClip Page => I.page;
        public static AudioClip Water => I.water;
        public static AudioClip Key => I.key;
        public static AudioClip Register => I.register;
        public static AudioClip LightSwitch => I.lightSwitch;
        public static AudioClip DoorLocked => I.doorLocked;
        public static AudioClip DoorOpen => I.doorOpen;
        public static AudioClip ClosetDoor => I.closetDoor;
        public static AudioClip Grinder => I.grinder;
        public static AudioClip CoffeeMachine => I.coffeeMachine;
        public static AudioClip PhoneRing => I.phoneRing;
        public static AudioClip FireRoar => I.fireRoar;
        public static AudioClip Dishes => I.dishes != null ? I.dishes : I.pickup;
        public static AudioClip MonsterStep => Pick(I.monsterSteps);
        public static AudioClip MonsterBreath => I.monsterBreath;
        public static AudioClip MonsterGrowl => I.monsterGrowl;
        public static AudioClip MonsterAttack => I.monsterAttack;
        public static AudioClip MonsterScream => I.monsterScream;
        public static AudioClip UiClick => I.uiClick;
        public static AudioClip TabletOpen => I.tabletOpen;
        public static AudioClip TabletSwitch => I.tabletSwitch;
        public static AudioClip JazzMusic => I.jazzMusic;
    }
}
