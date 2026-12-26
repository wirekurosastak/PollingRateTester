using System.Globalization;
using Wireinput.Measuring;

namespace Wireinput;

/// <summary>Everything the program says, in English and Hungarian.</summary>
public static class Texts
{
    /// <summary>The language of the system. The tests set it.</summary>
    internal static bool IsHungarian { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "hu";

    private static string Pick(string english, string hungarian) => IsHungarian ? hungarian : english;

    // The window
    public static string Mouse => Pick("Mouse", "Egér");
    public static string PollingRate => "Polling rate";
    public static string Keyboard => Pick("Keyboard", "Billentyűzet");
    public static string Gamepad => Pick("Gamepad", "Kontroller");
    public static string Start => Pick("Start Capture", "Indítás");
    public static string Pause => Pick("Pause", "Szünet");
    public static string Reset => Pick("Reset", "Újrakezdés");
    public static string Copy => Pick("Copy results", "Eredmény másolása");
    public static string Close => Pick("Close", "Bezárás");
    public static string CopyCommand => Pick("Copy command", "Parancs másolása");
    public static string AnyMouse => Pick("The mouse you move", "Amelyik egeret mozgatod");
    public static string AnyKeyboard => Pick("All keyboards", "Minden billentyűzet");
    public static string UpTo(int hertz) => Pick($"up to {hertz} Hz", $"legfeljebb {hertz} Hz");

    // What to do
    public static string NoMouse => Pick("Plug in a mouse", "Csatlakoztass egy egeret");
    public static string NoKeyboard => Pick("Plug in a keyboard", "Csatlakoztass egy billentyűzetet");
    public static string NoGamepad => Pick("Plug in a gamepad", "Csatlakoztass egy kontrollert");
    public static string MouseReady => Pick("Start, then try everything", "Indítsd el, és próbálj ki mindent");
    public static string RateReady => Pick("Start, then move your mouse", "Indítsd el, és mozgasd az egeret");
    public static string RateMoving => Pick("Move your mouse in fast circles", "Körözz gyorsan az egérrel");
    public static string KeyboardReady => Pick("Start, then press every key", "Indítsd el, és nyomj meg mindent");
    public static string KeyboardMoving => Pick("Press every key once", "Nyomj meg minden billentyűt");
    public static string GamepadReady => Pick("Start, then move the sticks", "Indítsd el, és mozgasd a karokat");
    public static string GamepadMoving => Pick("Turn both sticks all around", "Forgasd körbe a karokat");

    // The status bar
    public static string Waiting => Pick("Waiting", "Vár");
    public static string Capturing => Pick("Capturing", "Mér");
    public static string Paused => Pick("Paused", "Szünetel");
    public static string AskingPermission => Pick("Waiting for your permission…", "Az engedélyedre vár…");
    public static string NotAllowed => Pick("Not allowed. Start again to be asked again.", "Nem kapott engedélyt. Indítsd újra, és újra megkérdezi.");
    public static string Gone => Pick("The device was unplugged", "Az eszközt kihúzták");
    public static string CannotOpen(string details) => Pick($"The device can't be opened. {details}", $"Az eszközt nem lehet megnyitni. {details}").Trim();
    public static string NotInFront => Pick("Click this window: it only measures while it's in front", "Kattints erre az ablakra: csak akkor mér, ha ez van elöl");
    public static string Copied => Pick("Copied", "Vágólapra másolva");
    public static string Samples => Pick("Reports", "Jelentés");
    public static string Jitter => Pick("Jitter", "Ingadozás");
    public static string LongestGap => Pick("Longest gap", "Leghosszabb szünet");

    // Permission on Linux
    public static string PermissionTitle => Pick("Linux keeps this device closed", "A Linux zárva tartja ezt az eszközt");
    public static string PermissionText => Pick(
        "That protects your passwords, but nobody here can ask you for permission. Run this command in a terminal, then start again. It's undone when you unplug the device.",
        "Ez a jelszavaidat védi, de itt nincs, ami engedélyt kérjen tőled. Futtasd ezt a parancsot egy terminálban, aztán indítsd újra. Ha kihúzod az eszközt, magától visszaáll.");

    // The rate
    public static string Current => Pick("CURRENT", "MOST");
    public static string Average => Pick("AVERAGE", "ÁTLAG");
    public static string Max => "MAX";
    public static string Min => "MIN";
    public static string OnTime => Pick("ON TIME", "IDŐBEN");
    public static string LastSeconds => Pick("last 10 seconds", "utolsó 10 másodperc");
    public static string PeakObserved => Pick("peak observed", "legtöbb");
    public static string LowestObserved => Pick("lowest observed", "legkevesebb");
    public static string ReportsOnTime => Pick("of the reports", "a jelentésekből");
    public static string LiveRate => Pick("LIVE POLLING RATE", "POLLING RATE ÉLŐBEN");
    public static string Distribution => Pick("TIME BETWEEN REPORTS", "KÉT JELENTÉS KÖZTI IDŐ");

    // The mouse
    public static string ButtonsAndWheel => Pick("BUTTONS AND WHEEL", "GOMBOK ÉS GÖRGŐ");
    public static string Sensitivity => Pick("REAL SENSITIVITY", "VALÓDI ÉRZÉKENYSÉG");
    public static string Result => Pick("RESULT", "EREDMÉNY");
    public static string Wheel => Pick("Wheel", "Görgő");
    public static string Sideways => Pick("Sideways", "Oldalra");
    public static string WheelSideways => Pick("Wheel sideways", "Görgő oldalra");
    public static string WheelSteps(int up, int down) => $"↑ {up}   ↓ {down}";
    public static string WheelStepsSideways(int left, int right) => $"← {left}   → {right}";
    public static string WrongWay(int count) => Pick($"{count} the wrong way", $"{count} visszaugrás");
    public static string Bounced(int count) => Pick($"{count} bounced", $"{count} pattogott");
    public static string Held(string time) => Pick($"held for {time}", $"{time}-ig nyomva");
    public static string Movement => Pick("MOVEMENT", "MOZGÁS");
    public static string DrawCircles => Pick("Draw circles. With a good sensor, the line is smooth.", "Rajzolj köröket. Ha jó az érzékelő, sima a vonal.");
    public static string CpiHelp => Pick("Put the mouse at the start of a ruler. Press Measure, and move it straight along.", "Tedd az egeret egy vonalzó elejéhez. Nyomd meg a Mérést, és told végig egyenesen.");
    public static string CpiMoving => Pick("Move it straight along the ruler, then press Enter.", "Told végig a vonalzón, aztán nyomj Entert.");
    public static string Measure => Pick("Measure", "Mérés");
    public static string Done => Pick("Done (Enter)", "Kész (Enter)");
    public static string Distance => Pick("Distance (cm)", "Távolság (cm)");

    public static string MouseButton(int code) => (code - Input.Keys.FirstMouseButton) switch
    {
        0 => Pick("Left", "Bal"),
        1 => Pick("Right", "Jobb"),
        2 => Pick("Middle", "Középső"),
        3 => Pick("Back", "Vissza"),
        4 => Pick("Forward", "Előre"),
        var other => Pick($"Button {other + 1}", $"{other + 1}. gomb"),
    };

    /// <summary>What to do next. Whatever is missing on the mouse, or broken, stays there.</summary>
    public static string Try(MousePart part) => part switch
    {
        MousePart.Left => Pick("Press the left button", "Nyomd meg a bal gombot"),
        MousePart.Right => Pick("Press the right button", "Nyomd meg a jobb gombot"),
        MousePart.Middle => Pick("Click the wheel", "Kattints a görgővel"),
        MousePart.WheelUp => Pick("Turn the wheel up", "Görgess felfelé"),
        MousePart.WheelDown => Pick("Turn the wheel down", "Görgess lefelé"),
        MousePart.Movement => Pick("Move the mouse onto the picture", "Vidd az egeret a képre"),
        _ => Pick("Now the side buttons, if it has any", "Most az oldalsó gombok, ha vannak"),
    };

    public static string NameOf(MousePart part) => part switch
    {
        MousePart.Movement => Pick("Movement", "Mozgás"),
        MousePart.Left => MouseButton(Input.Keys.FirstMouseButton),
        MousePart.Right => MouseButton(Input.Keys.FirstMouseButton + 1),
        MousePart.Middle => MouseButton(Input.Keys.FirstMouseButton + 2),
        MousePart.WheelUp => $"{Wheel} ↑",
        MousePart.WheelDown => $"{Wheel} ↓",
        _ => throw new ArgumentOutOfRangeException(nameof(part), "Nobody can say that side buttons are missing."),
    };

    // The keyboard
    public static string KeysTested => Pick("KEYS TESTED", "KIPRÓBÁLVA");
    public static string DifferentKeys => Pick("different keys", "különböző billentyű");
    public static string Presses => Pick("PRESSES", "LEÜTÉS");
    public static string InAll => Pick("in all", "összesen");
    public static string AtOnce => Pick("AT ONCE", "EGYSZERRE");
    public static string MostHeld => Pick("most keys held", "legtöbb lenyomva");
    public static string BouncedTitle => Pick("BOUNCED", "PATTOGOTT");
    public static string OnePressTwice => Pick("one press came twice", "egy leütés kétszer jött");
    public static string OtherKeys(string names) => Pick($"Other keys: {names}", $"Egyéb billentyűk: {names}");
    public static string KeepKeys => Pick(
        "Keep the keys to this window: Super and Alt+Tab do nothing. Hold Esc for 2 seconds to end it.",
        "Maradjanak itt a leütések: a Super és az Alt+Tab nem csinál semmit. Az Esc 2 másodpercig nyomva befejezi.");

    // The gamepad
    public static string LeftStick => Pick("LEFT STICK", "BAL KAR");
    public static string RightStick => Pick("RIGHT STICK", "JOBB KAR");
    public static string TriggersAndButtons => Pick("TRIGGERS AND BUTTONS", "RAVASZOK ÉS GOMBOK");
    public static string Drift => Pick("Off the middle at rest", "Eltérés középen");
    public static string DeadZone => Pick("Dead zone it needs", "Szükséges holttér");
    public static string OffCircle => Pick("Off a perfect circle", "Eltérés a körtől");

    public static string GamepadButton(int code) => code switch
    {
        0 => "A / ✕", 1 => "B / ○", 2 => "X / □", 3 => "Y / △", 4 => "Back", 5 => "Guide", 6 => "Start", 7 => "L3", 8 => "R3", 9 => "LB / L1", 10 => "RB / R1",
        11 => "↑", 12 => "↓", 13 => "←", 14 => "→",
        20 => "Touchpad",
        _ => Pick($"Button {code + 1}", $"{code + 1}. gomb"),
    };

    // What it means
    public static string EverythingWorks => Pick("Everything works", "Minden működik");
    public static string NotAllTried => Pick("Not everything was tried", "Nem próbáltál ki mindent");
    public static string WornButtons(List<string> names) => names.Count switch
    {
        1 => Pick($"Worn button: {names[0]}", $"Kopott gomb: {names[0]}"),
        <= 3 => Pick($"Worn buttons: {string.Join(", ", names)}", $"Kopott gomb: {string.Join(", ", names)}"),
        var count => Pick($"{count} worn buttons", $"{count} kopott gomb"),
    };
    public static string WornWheel => Pick("The wheel jumps back", "A görgő visszaugrik");
    public static string NothingCameFrom(string names) => Pick($"Nothing came from: {names}", $"Innen nem jött semmi: {names}");
    public static string HowToRead => Pick(
        "What works turns green. If you tried something and it didn't, it's broken.",
        "Ami működik, zöldre vált. Ha kipróbáltál valamit, és nem lett zöld, az rossz.");
    public static string AllArrives => Pick(
        "The left, right and middle button, the wheel and the movement work.",
        "A bal, a jobb és a középső gomb, a görgő és a mozgás is működik.");
    public static string TestLonger => Pick(
        "A worn part only fails now and then. To find out, click 20 times, and turn the wheel for a while.",
        "Ami kopik, csak néha hibázik. Hogy kiderüljön, kattints húszat, és tekerd egy ideig a görgőt.");
    public static string MoveFast => Pick(
        "Move fast: a slow hand leaves gaps that aren't the fault of the mouse.",
        "Mozgasd gyorsan: a lassú kéz szüneteket hagy, amikről az egér nem tehet.");
    public static string RateTitle(int hertz, bool isSteady) => isSteady ? Pick($"{hertz} Hz, steady", $"{hertz} Hz, egyenletes") : Pick($"{hertz} Hz, but not steady", $"{hertz} Hz, de nem egyenletes");
    public static string RateGood(int hertz, string percent) => Pick($"It reports {hertz} times a second, and {percent} of the reports come on time.", $"Másodpercenként {hertz}-szer jelent, és a jelentések {percent}-a időben jön.");
    public static string RateBad(int hertz, string percent) => Pick(
        $"It's set to {hertz} reports a second, but only {percent} come on time. Try another USB port, without a hub in between. For a wireless one, put the receiver closer.",
        $"Másodpercenként {hertz} jelentésre van állítva, de csak {percent} jön időben. Próbálj másik USB-portot, elosztó nélkül. Ha vezeték nélküli, tedd közelebb a vevőt.");
    public static string CouldBeFaster(int hertz) => Pick(
        $"Its USB connection allows up to {hertz} reports a second. Many devices let you choose the rate, in their settings or with a button.",
        $"Az USB-kapcsolata legfeljebb {hertz} jelentést enged másodpercenként. Sok eszközön ez állítható, a programjában vagy egy gombbal.");
    public static string ButtonBounced(string name, int count, string gap) => Pick(
        $"{name}: bounced {count}×, once after only {gap} ms. One click arrived as two: its switch is wearing out.",
        $"{name}: {count}× pattogott, volt, hogy {gap} ms után. Egy kattintás kettőnek számított: kopik a kapcsolója.");
    public static string NoButtonBounced(int clicks) => Pick($"No button bounced in {clicks} clicks.", $"{clicks} kattintásból egy gomb sem pattogott.");
    public static string WheelJumped(int count, int steps) => Pick(
        $"The wheel jumped back {count}× in {steps} steps. That's dust in it, or wear. Compressed air often helps.",
        $"A görgő {count}× visszaugrott {steps} lépésből. Por van benne, vagy kopik. A sűrített levegő gyakran segít.");
    public static string WheelGood(int steps) => Pick($"The wheel never jumped back in {steps} steps.", $"A görgő {steps} lépésből egyszer sem ugrott vissza.");
    public static string KeysBounced(string keys) => Pick($"These keys bounced, so one press arrived as two: {keys}. Their switches are dirty or worn.", $"Ezek a billentyűk pattogtak, így egy leütés kettőnek számított: {keys}. Koszos vagy kopott a kapcsolójuk.");
    public static string NoKeyBounced(int presses) => Pick($"No key bounced in {presses} presses.", $"{presses} leütésből egy billentyű sem pattogott.");
    public static string ManyAtOnce(int count) => Pick($"It sent {count} keys at the same time. That's more than anyone needs in a game.", $"Egyszerre {count} billentyűt küldött. Ennyi egy játékban sem kell.");
    public static string StickCentred(string stick, string drift) => Pick($"{stick}: it comes back to the middle well, at most {drift} off.", $"{stick}: jól visszaáll középre, legfeljebb {drift} az eltérés.");
    public static string StickDrifts(string stick, string drift, string zone) => Pick(
        $"{stick}: it comes to rest up to {drift} off the middle. A dead zone of {zone} in the game hides that.",
        $"{stick}: akár {drift} eltéréssel áll meg középen. A játékban beállított {zone} holttér elrejti.");
    public static string StickShort(string stick, string reach) => Pick($"{stick}: in one direction it only reaches {reach}. Some games never see a full run there.", $"{stick}: az egyik irányban csak {reach}-ig ér el. Van játék, amelyik arra sosem lát teljes futást.");
    public static string StickNotRound(string stick, string error) => Pick($"{stick}: its edge is {error} off a circle, so diagonals count for too much.", $"{stick}: a széle {error} eltér a körtől, ezért az átló túl sokat számít.");
    public static string StickRound(string stick, string error) => Pick($"{stick}: it reaches the whole edge, {error} off a perfect circle.", $"{stick}: a teljes szélét eléri, {error} az eltérés a tökéletes körtől.");
    public static string ReportsLost(int times) => Pick(
        $"The computer was too busy and lost some reports {times}×. They don't count, so the results stay right.",
        $"A gép {times}× túlterhelt volt, és elveszett pár jelentés. Ezek nem számítanak bele, az eredmény helyes.");
    public static string SensitivityResult(int cpi) => Pick($"The real sensitivity is {cpi} CPI.", $"A valódi érzékenység {cpi} CPI.");
}
