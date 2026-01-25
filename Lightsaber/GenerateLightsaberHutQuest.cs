using LudeonTK;
using RimWorld;
using RimWorld.QuestGen;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightsaber
{
    internal class GenerateLightsaberHutQuest
    {
        [DebugAction("The Force", "Generate Lightsaber Hut", false, false, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void GenerateLabQuest()
        {

            Slate slate = new Slate();
            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(LightsaberDefOf.Force_Lightsaber_AncientHut, slate);

            QuestUtility.SendLetterQuestAvailable(quest);
        }
    }
}
