using MonoMod.RuntimeDetour;
using SerousCommonLib.API.IO;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace SerousCommonLib.API.Compat;

internal static class VariantGuidSerializing
{
    private static Hook On_TagSerializer_AddSerializer;
    private delegate void orig_TagSerializer_AddSerializer(TagSerializer serializer);
    private delegate void hook_TagSerializer_AddSerializer(orig_TagSerializer_AddSerializer orig, TagSerializer serializer);

    internal static void ApplyHooks()
    {
        On_TagSerializer_AddSerializer = new Hook(typeof(TagSerializer).GetMethod(nameof(TagSerializer.AddSerializer), BindingFlags.NonPublic | BindingFlags.Static), new hook_TagSerializer_AddSerializer(Hook_TagSerializer_AddSerializer));
    }

    internal static void RevertHooks()
    {
        On_TagSerializer_AddSerializer = null;
    }

    private static void Hook_TagSerializer_AddSerializer(orig_TagSerializer_AddSerializer orig, TagSerializer serializer)
    {
        if (serializer.Type == typeof(Guid) && TagSerializer.TryGetSerializer(typeof(Guid), out TagSerializer existingSerializer))
        {
            // A serializer already exists, attempt to merge the logic of both serializers

            if (existingSerializer is SerializerGroup serializerGroup)
            {
                // Add the incoming serializer to the existing group
                serializerGroup.otherSerializers.Add(serializer);
            }
            else if (existingSerializer is GuidSerializer)
            {
                // Group the incoming serializer with this library's serializer
                TagSerializer.serializers[typeof(Guid)] = SerializerGroup.CreateGroup(existingSerializer, serializer);
            }
            else if (serializer is GuidSerializer)
            {
                // Group the existing serializer with this library's serializer
                TagSerializer.serializers[typeof(Guid)] = SerializerGroup.CreateGroup(serializer, existingSerializer);
            }

            return;
        }

        // Fallback to default behavior
        orig(serializer);
    }

    [Autoload(false)]
    private class SerializerGroup : TagSerializer
    {
        public readonly TagSerializer librarySerializer;
        public readonly List<TagSerializer> otherSerializers = [];

        private SerializerGroup(TagSerializer intendedSerializer)
        {
            librarySerializer = intendedSerializer;
        }

        public static TagSerializer CreateGroup(TagSerializer intendedSerializer, TagSerializer otherSerializer)
        {
            Mod mod = intendedSerializer.Mod;

            SerializerGroup serializer = new(intendedSerializer)
            {
                Mod = mod
            };

            // Force the library mod to accept this group
            bool oldState = mod.loading;
            mod.loading = true;
            mod.Content.Add(serializer);
            ContentInstance.Register(serializer);
            mod.loading = oldState;

            serializer.otherSerializers.Add(otherSerializer);
            return serializer;
        }

        public override Type Type => typeof(Guid);

        public override Type TagType => typeof(object);

        public override object Serialize(object value)
        {
            // Always serialize with this library's serializer
            return librarySerializer.Serialize(value);
        }

        private object Serialize(Guid value) => Serialize((object)value);

        public override object Deserialize(object tag)
        {
            Type type = tag.GetType();

            if (type == librarySerializer.TagType && tag is TagCompound tagCompound && GuidSerializer.IsValidTag(tagCompound))
            {
                // Value was as expected
                return librarySerializer.Deserialize(tag);
            }

            foreach (TagSerializer serializer in otherSerializers)
            {
                try
                {
                    if (serializer.TagType == type)
                        return serializer.Deserialize(tag);
                }
                catch (InvalidCastException)
                {
                    // Deserialization likely failed at the "Deserialize((S)tag)" call in TagSerializer
                    // The tag does not match this serializer's expected tag
                }
            }

            throw new InvalidCastException($"No deserializer for object type \"{typeof(Guid).FullName}\" matched the provided tag type \"{type.FullName}\".");
        }

        public override IList SerializeList(IList value)
        {
            return ((IList<Guid>)value).Select(Serialize).ToList();
        }

        public override IList DeserializeList(IList value)
        {
            return ((IList<object>)value).Select(Deserialize).ToList();
        }
    }
}
