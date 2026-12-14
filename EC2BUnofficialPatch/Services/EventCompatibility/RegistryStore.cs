using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace EC2BUnofficialPatch.Services.EventCompatibility
{
    internal sealed class IdRegistry
    {
        [JsonProperty(Required = Required.Always)] public int Version = 1;
        [JsonProperty(Required = Required.Always)] public Dictionary<string, string> Owners = new Dictionary<string, string>();
        [JsonProperty(Required = Required.Always)] public Dictionary<string, int> Aliases = new Dictionary<string, int>();

        internal IdRegistry Copy()
        {
            if (Version != 1 || Owners == null || Aliases == null)
                throw new InvalidDataException("Unsupported or damaged ID registry");
            return new IdRegistry
            {
                Owners = new Dictionary<string, string>(Owners),
                Aliases = new Dictionary<string, int>(Aliases)
            };
        }
    }

    // Keep the standalone v1 schema. Never coerce malformed identity data into a new registry.
    internal sealed class RegistryStore
    {
        readonly string path;
        readonly string original;
        internal readonly IdRegistry Saved;

        public RegistryStore(string path)
        {
            this.path = path;
            try { original = File.ReadAllText(path); }
            catch (FileNotFoundException)
            {
                if (File.Exists(path + ".created") || File.Exists(path + ".bak"))
                    throw new InvalidDataException("固定 ID 映射丢失，请恢复 id-map.json，禁止为既有存档自动重分配。");
                Saved = new IdRegistry();
                return;
            }
            var doc = JObject.Parse(original, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (doc.Count != 3 || doc["Version"]?.Type != JTokenType.Integer || (int)doc["Version"] != 1 ||
                !(doc["Owners"] is JObject owners) || !(doc["Aliases"] is JObject aliases) ||
                owners.Properties().Any(p => p.Value.Type != JTokenType.String) ||
                aliases.Properties().Any(p => p.Value.Type != JTokenType.Integer))
                throw new InvalidDataException("ID 映射版本或内容不完整，请恢复 id-map.json。");
            Saved = doc.ToObject<IdRegistry>();
        }

        internal void Commit(IdRegistry registry)
        {
            if (original != null && File.ReadAllText(path) != original)
                throw new IOException("生成计划期间 ID 映射已变更，请重启。");

            bool unchanged = original != null &&
                JToken.DeepEquals(JObject.FromObject(Saved), JObject.FromObject(registry));
            string marker = path + ".created";
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool createdMarker = false;
            try
            {
                // Marker failure must not replace an existing standalone mapping.
                if (!unchanged) File.WriteAllText(temp, JsonConvert.SerializeObject(registry, Formatting.Indented));
                if (!File.Exists(marker))
                {
                    using (var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(stream))
                    {
                        createdMarker = true;
                        writer.WriteLine("Keep id-map.json with saves; do not regenerate IDs for an existing playthrough.");
                    }
                }
                if (unchanged) return; // Preserve the exact legacy bytes.
                if (original == null) File.Move(temp, path);
                else File.Replace(temp, path, path + ".bak");
            }
            catch
            {
                if (createdMarker && original == null && !File.Exists(path)) File.Delete(marker);
                throw;
            }
            finally { if (!unchanged) File.Delete(temp); }
        }
    }
}
