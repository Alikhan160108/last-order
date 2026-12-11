namespace LastOrder
{
    public static class NightTwo
    {
        public const string IntroFlag = "n2_intro";
        public const string PowerFlag = "n2_power";
        public const string Milk = "ing_milk";
        public const string Salt = "ing_salt";
        public const string Sugar = "ing_sugar";
        public const string Syrup = "ing_syrup";
        public const string CallFlag = "phone_supplier";
        public const int TotalFuses = 3;

        public static bool PowerOn => GameSession.Has(PowerFlag);

        public static bool Ready => PowerOn && GameSession.Has(Milk) && GameSession.Has(Salt) && GameSession.Has(Syrup);

        public static string Mark(bool done) => done ? "есть" : "нет";

        public static string Objective()
        {
            string power = PowerOn
                ? "Свет: есть"
                : GameSession.Fuses >= TotalFuses
                    ? "Вставь предохранители в щиток у входа"
                    : $"Найди предохранители: {GameSession.Fuses}/{TotalFuses}";
            bool sugar = GameSession.Has(Sugar);
            bool syrup = GameSession.Has(Syrup);
            string caramel = syrup ? "есть" : sugar ? (PowerOn ? "свари на плите (кухня)" : "нужна плита и свет") : "нет";
            return $"{power}\nМолоко: {Mark(GameSession.Has(Milk))} · Соль: {Mark(GameSession.Has(Salt))} · Жжёный сахар: {caramel}";
        }
    }
}
