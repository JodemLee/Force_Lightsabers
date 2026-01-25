using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;

namespace Lightsaber.Dueling_System
{
    internal class RitualBehaviorProperties_LightsaberDuel : DefModExtension
    {
        public int minSpectatorCells = 20;
        public int requiredDuelistCells = 2;
        public float previewRingRadius = 5.9f;

        public IntRange radiusRangeSpectators = new IntRange(5, 7);
        public int radiusRangeLeader = 3;
        public int radiusRangeDuelists = 2;

        // Optional: Sound def for the duel music
        public SoundDef duelMusicSoundDef;
    }
}
