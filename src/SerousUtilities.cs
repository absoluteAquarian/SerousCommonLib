using SerousCommonLib.API;
using SerousCommonLib.API.Compat;
using SerousCommonLib.API.Helpers;
using System;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace SerousCommonLib
{
#pragma warning disable CS1591
    public class SerousUtilities : Mod
    {
        public static SerousUtilities Instance => ModContent.GetInstance<SerousUtilities>();

        public SerousUtilities()
        {
            VariantGuidSerializing.ApplyHooks();
        }

        public override void Load()
        {
            LocalizationHelper.ForceLoadModHJsonLocalization(this);
        }

#if DEBUG
        public override void PostSetupContent()
        {
            // Verification that Guid serializing is handled correctly

            Guid guid = Guid.NewGuid();

            object serialized = TagIO.Serialize(guid);

            Guid deserialized = TagIO.Deserialize<Guid>(serialized);

            if (guid != deserialized)
            {
                Logger.Warn("Guid serialization failed to validate.");
            }

            try
            {
                Guid result = TagIO.Deserialize<Guid>(guid.ToString());
            }
            catch { }
        }
#endif

        public override void Unload()
        {
            VariantGuidSerializing.RevertHooks();
            ILHelper.ClearPatchSources();
        }
    }
}