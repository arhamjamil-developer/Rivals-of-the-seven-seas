namespace Rivals.Harbor
{
    /// <summary>
    /// Campaign narrative: a short log entry before every mission, a line after each victory,
    /// and the epilogue once the Crown of the Seven Seas is won.
    /// </summary>
    public static class VoyageStory
    {
        public readonly struct Beat
        {
            public readonly string Speaker, Intro, Victory;

            internal Beat(string speaker, string intro, string victory)
            {
                Speaker = speaker;
                Intro = intro;
                Victory = victory;
            }
        }

        // One beat per mission, in campaign order (sea * 3 + stage).
        private static readonly Beat[] Beats =
        {
            // Wreckwater Reef
            new("Mara Quell",
                "Old wrecks, shallow water, and raiders who know every gap. If we want the Crown, we start by surviving our own backyard.",
                "The reef is quiet again. Word will spread that the Lantern Wake still bites."),
            new("Ivo Cask",
                "Wreckers light false beacons at dawn to drag ships onto the rocks. I'll light something brighter.",
                "Their beacons are out and our powder is dry. A fine morning's work."),
            new("Mara Quell",
                "The raiding fleet is gathering in force to bury us in the reef. Break them here and the Strait opens up.",
                "The raiders scatter. Beyond the reef lies Corsair Strait, and the Commodore's guns."),

            // Corsair Strait
            new("Sable Kite",
                "The Strait is narrow and the cliffs are full of eyes. Commodore Vale wants the Crown for the Navy. We just want through.",
                "We slipped the first patrol. Vale will know our sails by now."),
            new("Boma",
                "Cannons on the cliffs, broadsides in the water. Keep our defenders apart and let them waste their shot.",
                "The cliff guns are silent. Only the blockade stands between us and open water."),
            new("Mara Quell",
                "Vale's blockade spans the Strait from rock to rock. He thinks a wall of ships can stop a crew with nothing to lose.",
                "The blockade breaks! Vale limps home, and he left a chart to the Drowned Sound behind."),

            // Drowned Sound
            new("Ketu",
                "Hear the bells under the fog? Divers ring them to call the drowned back up. Sink what rises, and sink it fast.",
                "The bells have stopped for now. I don't like how the water still hums."),
            new("Ketu",
                "The Wraith's divers keep raising the fallen. Every enemy we leave in the water is one that comes back.",
                "The dead stay down. The Keelchain Wraith knows we're coming."),
            new("Mara Quell",
                "The Keelchain Wraith demands a toll from every ship in the Sound. Today we pay in cannon fire.",
                "The Wraith's chains go slack. The Sound opens east, toward the fires of the Ember Shoals."),

            // Ember Shoals
            new("Ivo Cask",
                "Ash on the tide means powder runners close by. They come in packs, so spread out or burn together.",
                "Not a scorch on the deck. Well, not a big one."),
            new("Ivo Cask",
                "A powder run is coming through, barrels stacked high enough to level a fort. Let's make sure they never arrive.",
                "Their powder is at the bottom of the shoals. My kind of fireworks."),
            new("Boma",
                "The whole shoal is ablaze and the runners are using the smoke for cover. Hold the hull and wait for them to show.",
                "The fires die out behind us. Ahead, green water and the Saffron Queen's armada."),

            // Saffron Reach
            new("Sable Kite",
                "The Green Channel belongs to the Saffron Queen. Her surgeons patch her raiders mid-fight, so finish what you start.",
                "Through the channel. Her healers can't mend what's already sunk."),
            new("Mara Quell",
                "The Queen's armada lives on its lifeline of surgeon ships. Cut it, and the rest will crumble.",
                "The lifeline is cut. The Queen now has to fight us herself."),
            new("Boma",
                "The Saffron Queen sails in person, with every ship she owns. Stand firm and keep the hull above water.",
                "The Queen strikes her colors. She whispers one word as she goes: Frostwake."),

            // Frostwake Expanse
            new("Ketu",
                "Out here the cold slows everything, even our Energy. Make every card count.",
                "We made it through the floes. My fingers may never thaw."),
            new("Sable Kite",
                "Something keeps watch from the ice. The frozen watch doesn't sleep and doesn't forgive mistakes.",
                "The watchers are broken. Beyond the ice, something enormous is stirring."),
            new("Boma",
                "The Shattermast Golem guards the last passage to the Crown. It's built from the masts of every ship it ever sank.",
                "Shattermast falls apart on the ice. The Maelstrom Crown is on the horizon."),

            // Maelstrom Crown
            new("Mara Quell",
                "This is the eye of the storm. Every rival who wants the Crown is here, and none of them are friends.",
                "We held the eye. The storm itself seems to be watching now."),
            new("Ivo Cask",
                "The Gullet is charging: a ship that swallows other ships whole. Fill its mouth with cannonballs.",
                "The Gullet sinks for good. Only the Crown remains."),
            new("Mara Quell",
                "This is it, Captain. Seven seas behind us and one crown ahead. Hold the line one last time.",
                "The Crown of the Seven Seas is ours. Every harbor will know the Lantern Wake.")
        };

        public const string EpilogueTitle = "Ruler of the Seven Seas";
        public const string Epilogue =
            "The Maelstrom falls silent and the Crown is yours. Vale, the Wraith, the Queen and the Gullet are now just stories told in harbor taverns.\n\nThe seas are never quiet for long. Endless Defense is waiting whenever you want to test your crew again.";

        public static Beat For(VoyageMission mission) =>
            mission == null || (uint)mission.Index >= Beats.Length ? default : Beats[mission.Index];

        /// <summary>Intro text for the pre-mission overlay: story log, speaker, then the objective.</summary>
        public static string Briefing(VoyageMission mission)
        {
            var beat = For(mission);
            string header = $"<color=#8fd9de>{mission.Sea.Name}  ·  Mission {mission.Stage + 1} of {VoyageCampaign.MissionsPerSea}</color>";
            if (string.IsNullOrEmpty(beat.Intro)) return $"{header}\n{mission.Brief}";
            return $"{header}\n<i>“{beat.Intro}”</i>\n<color=#f3c46e>— {beat.Speaker}</color>\n\n<b>{mission.Brief}</b>";
        }
    }
}
