using System;
using System.Collections.Generic;

// The four voices of the reef. Riff → Create Animal Personalities writes them into assets (to be edited there);
// the game falls back to them when an asset is missing. Zone names carry their own adjective ending
// ("Nördliche Abbruchkante"), so lines quote them instead of putting an article in front.
public static class AnimalPersonalityDefaults
{
    public static string SpeakerName(AnimalType animal) => animal switch
    {
        AnimalType.Crab     => "Krabbe Kalle",
        AnimalType.Turtle   => "Schildkröte Selma",
        AnimalType.MantaRay => "Mantarochen Mira",
        AnimalType.Shark    => "Hai Henrik",
        _                   => AnimalTypeNames.DisplayName(animal),
    };

    public static string Tone(AnimalType animal) => animal switch
    {
        AnimalType.Crab     => "Knapp und praktisch: kurze Sätze, kein Drumherum.",
        AnimalType.Turtle   => "Weise und ruhig: langsam, bildhaft, geduldig.",
        AnimalType.MantaRay => "Poetisch und mystisch: Licht, Strömung, Gezeiten.",
        AnimalType.Shark    => "Grummelig, aber auf seine Art fürsorglich.",
        _                   => string.Empty,
    };

    public static IReadOnlyList<string> Lines(AnimalType animal, DialogSituation situation) =>
        Table.TryGetValue(animal, out Dictionary<DialogSituation, string[]> voice) &&
        voice.TryGetValue(situation, out string[] lines)
            ? lines
            : Array.Empty<string>();

    private static readonly Dictionary<AnimalType, Dictionary<DialogSituation, string[]>> Table =
        new Dictionary<AnimalType, Dictionary<DialogSituation, string[]>>
        {
            [AnimalType.Crab] = new Dictionary<DialogSituation, string[]>
            {
                [DialogSituation.Greeting] = new[]
                {
                    "He, {player}! Kurz Zeit?",
                    "Gut, dass du kommst. Ich hab was.",
                    "Du schon wieder. Passt gut.",
                    "Halt mal an. Arbeit für dich.",
                },
                [DialogSituation.ZoneConcern] = new[]
                {
                    "„{zone}“ ist zugemüllt. {amount} Teile, raus damit.",
                    "In „{zone}“ liegt Müll rum. Sammel {amount} Stück ein, dann ist Ruhe.",
                    "Mein Revier ist „{zone}“. Da liegt jetzt Zeug, das nicht hingehört. {amount} Stück.",
                    "Kurz und knapp: „{zone}“, {amount} Teile Müll. Machst du das?",
                },
                [DialogSituation.FloodConcern] = new[]
                {
                    "{trash}. Überall {trash}. Bring {amount} Stück weg.",
                    "Die Strömung hat {trash} angeschwemmt. {amount}× einsammeln, bitte.",
                    "Ich stolpere dauernd über {trash}. {amount} Stück, dann reden wir weiter.",
                },
                [DialogSituation.Reward] = new[]
                {
                    "Gibt {reward}. Fair, oder?",
                    "{reward}. Mehr hab ich nicht, mehr brauchst du nicht.",
                    "Für dich: {reward}. Abgemacht?",
                },
                [DialogSituation.Where] = new[]
                {
                    "„{zone}“. {geology}, rund {depth} m tief. Nicht zu verfehlen.",
                    "Schwimm nach „{zone}“ – {geology}, etwa {depth} m. Steht auf der Karte.",
                    "„{zone}“, {depth} m runter. {geology}. Du findest es.",
                },
                [DialogSituation.Accepted] = new[]
                {
                    "Gut. Ich warte hier.",
                    "Abgemacht. Beeil dich.",
                    "Prima. Und lass nichts liegen.",
                },
                [DialogSituation.Declined] = new[]
                {
                    "Auch gut. Frag ich wen anders.",
                    "Schade. Dann eben später.",
                    "Na schön. Der Müll läuft nicht weg.",
                },
                [DialogSituation.Progress] = new[]
                {
                    "{progress} von {amount}. Noch {remaining}.",
                    "Läuft. {progress}/{amount}.",
                    "Noch {remaining} Stück. Nicht nachlassen.",
                },
                [DialogSituation.Thanks] = new[]
                {
                    "Sauber. Hier, {reward}.",
                    "Gute Arbeit. {reward} gehört dir.",
                    "Danke. Ehrlich. Nimm {reward}.",
                },
            },

            [AnimalType.Turtle] = new Dictionary<DialogSituation, string[]>
            {
                [DialogSituation.Greeting] = new[]
                {
                    "Ah, {player}, da bist du. Bleib einen Moment bei mir.",
                    "Langsam, kleiner Schwimmer. Ich habe auf dich gewartet.",
                    "Die Strömung hat dich zu mir getragen. Das ist gut.",
                    "Hundert Jahre schwimme ich schon hier. Hör mir kurz zu.",
                },
                [DialogSituation.ZoneConcern] = new[]
                {
                    "In „{zone}“ sammelt sich der Müll der Menschen. {amount} Teile – das Riff erstickt daran.",
                    "Heute bin ich an „{zone}“ vorbeigezogen. {amount} Stück Müll liegen dort, wo früher Seegras wuchs.",
                    "„{zone}“ braucht Hilfe. Wenn du {amount} Teile fortträgst, kann es wieder atmen.",
                },
                [DialogSituation.FloodConcern] = new[]
                {
                    "So viel {trash} habe ich lange nicht gesehen. Sammle {amount} Stück, bevor die Strömung es weiterträgt.",
                    "Die See bringt uns {trash}, immer mehr. {amount} Stück wären ein Anfang.",
                    "Manche Tiere halten {trash} für Futter. Sammle {amount}, und du rettest mehr Leben, als du ahnst.",
                },
                [DialogSituation.Reward] = new[]
                {
                    "Ich gebe dir {reward}. Pflanze sie mit Geduld.",
                    "{reward} – aus meinem Garten. Sie wachsen langsam, aber sie wachsen.",
                    "Für deine Mühe: {reward}. Das Riff vergisst nicht, wer ihm hilft.",
                },
                [DialogSituation.Where] = new[]
                {
                    "„{zone}“ liegt dort, wo das Wasser {depth} Meter tief ist. {geology}. Die Karte zeigt dir den Weg.",
                    "Suche „{zone}“ – {geology}, etwa {depth} Meter unter der Oberfläche.",
                    "Folge dem Grund bis „{zone}“. {geology}, rund {depth} Meter tief. Du wirst es spüren.",
                },
                [DialogSituation.Accepted] = new[]
                {
                    "Danke. Nimm dir Zeit, aber vergiss es nicht.",
                    "Ich wusste, dass du ja sagst.",
                    "Gut. Das Meer wird es dir danken.",
                },
                [DialogSituation.Declined] = new[]
                {
                    "Jede Strömung hat ihre Zeit. Komm wieder, wenn du bereit bist.",
                    "Ich verstehe. Auch Schildkröten tun nicht alles auf einmal.",
                    "Dann ein andermal. Ich bin geduldig.",
                },
                [DialogSituation.Progress] = new[]
                {
                    "{progress} von {amount}. Ein Stein nach dem anderen.",
                    "Du hast schon {progress}. Noch {remaining}, dann ist es geschafft.",
                    "Geduld. {remaining} fehlen noch.",
                },
                [DialogSituation.Thanks] = new[]
                {
                    "Du hast es geschafft. Hier, {reward} – möge es wachsen.",
                    "Ich sehe den Grund wieder. Danke. Nimm {reward}.",
                    "So beginnt Heilung. {reward} gehört dir.",
                },
            },

            [AnimalType.MantaRay] = new Dictionary<DialogSituation, string[]>
            {
                [DialogSituation.Greeting] = new[]
                {
                    "Ich habe deinen Schatten im Licht gesehen. Hör zu.",
                    "Die Wellen flüstern deinen Namen, {player}.",
                    "Gleite mit mir, nur einen Atemzug lang.",
                    "Aus der Weite komme ich zu dir. Ich trage eine Bitte.",
                },
                [DialogSituation.ZoneConcern] = new[]
                {
                    "Über „{zone}“ liegt ein grauer Schleier. {amount} Fremdkörper trüben den Tanz des Lichts.",
                    "In „{zone}“ singt das Riff leiser. {amount} Teile Müll lasten auf ihm.",
                    "Ich sah „{zone}“ von oben: {amount} Narben im Sand. Nimm sie fort.",
                },
                [DialogSituation.FloodConcern] = new[]
                {
                    "Ein Schwarm aus {trash} treibt mit der Strömung. Fang {amount} davon ein.",
                    "{trash}, so zahlreich wie Sterne in klarer Nacht. {amount} Stück gehören nicht ins Meer.",
                    "Die Gezeiten haben {trash} gebracht. Sammle {amount}, und das Wasser wird wieder klar.",
                },
                [DialogSituation.Reward] = new[]
                {
                    "Ich schenke dir {reward} – Keime aus dem tiefen Blau.",
                    "{reward}, gewiegt vom Mondlicht. Sie gehören dir.",
                    "Was ich gebe: {reward}. Was du gibst: ein freieres Riff.",
                },
                [DialogSituation.Where] = new[]
                {
                    "„{zone}“ – {geology}, {depth} Meter unter dem Spiegel der Welt.",
                    "Folge dem Licht hinab bis „{zone}“. {geology}, etwa {depth} Meter tief.",
                    "Wo „{zone}“ liegt, wird es {depth} Meter still. {geology}.",
                },
                [DialogSituation.Accepted] = new[]
                {
                    "Dann gleite, und das Wasser trägt dich.",
                    "Ich spüre es schon: Das Riff atmet auf.",
                    "Möge die Strömung mit dir sein.",
                },
                [DialogSituation.Declined] = new[]
                {
                    "Auch die Flut zieht sich zurück. Ich warte.",
                    "Nicht jede Welle bricht sofort. Bis bald.",
                    "Ich ziehe weiter. Vielleicht kreuzen sich unsere Bahnen wieder.",
                },
                [DialogSituation.Progress] = new[]
                {
                    "{progress} von {amount} – ich sehe das Wasser heller werden.",
                    "Noch {remaining}. Das Licht kehrt zurück.",
                    "Du bist auf dem Weg. {progress} von {amount}.",
                },
                [DialogSituation.Thanks] = new[]
                {
                    "Das Wasser leuchtet wieder. Nimm {reward}.",
                    "Ich danke dir, Schwimmer. {reward} – für deine Hände.",
                    "Das Riff singt wieder. Hier, {reward}.",
                },
            },

            [AnimalType.Shark] = new Dictionary<DialogSituation, string[]>
            {
                [DialogSituation.Greeting] = new[]
                {
                    "Keine Angst. Ich beiße nur, wenn's sein muss. Hör zu.",
                    "Ja, ja, ich bin's. Der Hai. Bleib, wo du bist.",
                    "Grmpf. {player}. Hab dich gesucht. Kurz was Wichtiges.",
                    "Schwimm nicht weg. Ich mach das hier auch nicht gern.",
                },
                [DialogSituation.ZoneConcern] = new[]
                {
                    "„{zone}“ ist mein Jagdrevier, und es sieht aus wie eine Müllkippe. {amount} Teile. Weg damit.",
                    "In „{zone}“ hab ich mir fast die Flosse an Müll aufgerissen. {amount} Stück. Kümmer dich drum.",
                    "Die Kleinen in „{zone}“ verheddern sich in dem Zeug. {amount} Teile. Mach schon.",
                },
                [DialogSituation.FloodConcern] = new[]
                {
                    "{trash}. Ich kann's nicht mehr sehen. {amount} Stück, und zwar bald.",
                    "Irgendwer hat das Meer mit {trash} gefüttert. Sammle {amount} ein, bevor's einer frisst.",
                    "{amount}× {trash}. Ich würd's selbst machen, aber – Flossen.",
                },
                [DialogSituation.Reward] = new[]
                {
                    "{reward}. Erzähl keinem, dass ich nett war.",
                    "Du kriegst {reward}. Und jetzt guck nicht so.",
                    "{reward}. Ist doch was, oder?",
                },
                [DialogSituation.Where] = new[]
                {
                    "„{zone}“. {geology}, {depth} Meter tief. Da, wo's dunkel wird.",
                    "Runter nach „{zone}“, etwa {depth} Meter. {geology}. Pass auf dich auf.",
                    "„{zone}“ – {geology}. Rund {depth} Meter. Du findest es schon.",
                },
                [DialogSituation.Accepted] = new[]
                {
                    "Gut. Und lass dich nicht von irgendwelchen Quallen aufhalten.",
                    "Na also. Ich hab gewusst, dass auf dich Verlass ist.",
                    "Hmpf. Danke. Jetzt schwimm.",
                },
                [DialogSituation.Declined] = new[]
                {
                    "Auch recht. Wozu frag ich überhaupt.",
                    "Pff. Dann eben nicht. Aber schwimm vorsichtig.",
                    "Schon gut. Ich bin's gewohnt.",
                },
                [DialogSituation.Progress] = new[]
                {
                    "{progress} von {amount}. Geht doch.",
                    "Noch {remaining}. Trödel nicht.",
                    "{progress}/{amount}. Nicht schlecht – für einen Zweibeiner.",
                },
                [DialogSituation.Thanks] = new[]
                {
                    "Hm. Gut gemacht. Hier, {reward}.",
                    "Sieht besser aus. Viel besser. {reward} für dich.",
                    "Danke. Und jetzt vergiss, dass ich das gesagt hab. {reward}.",
                },
            },
        };
}
