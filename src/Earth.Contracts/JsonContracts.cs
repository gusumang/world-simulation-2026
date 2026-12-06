using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Earth.Contracts
{
    /// <summary>
    /// Strict JSON loading for hand-edited data files: camelCase property names, string enums
    /// (integers are rejected), unknown fields are errors, explicit nulls fall back to the class
    /// defaults, and every failure names the source file.
    /// </summary>
    public static class JsonContracts
    {
        // Settings are shared and immutable after creation so Newtonsoft can cache its type reflection.
        private static readonly JsonSerializerSettings LoadSettings = CreateSettings(NullValueHandling.Ignore);

        private static readonly JsonSerializerSettings SaveSettings = CreateSettings(NullValueHandling.Include);

        private static JsonSerializerSettings CreateSettings(NullValueHandling nullHandling)
        {
            return new JsonSerializerSettings
            {
                // Dictionary keys are data (ids), so they must keep their casing.
                ContractResolver = new DefaultContractResolver
                {
                    NamingStrategy = new CamelCaseNamingStrategy
                    {
                        ProcessDictionaryKeys = false,
                        OverrideSpecifiedNames = false,
                    },
                },
                MissingMemberHandling = MissingMemberHandling.Error,
                Converters = { new StringEnumConverter { AllowIntegerValues = false } },
                Formatting = Formatting.Indented,
                // On load an explicit null must not overwrite the initialized defaults (empty lists, "").
                NullValueHandling = nullHandling,
            };
        }

        public static T Load<T>(string json, string sourceName)
        {
            if (json == null)
            {
                throw new ContractException(sourceName, "JSON text is null");
            }

            if (json.Length > 0 && json[0] == '﻿')
            {
                json = json.Substring(1);
            }

            try
            {
                var value = JsonConvert.DeserializeObject<T>(json, LoadSettings);
                if (value == null)
                {
                    throw new ContractException(sourceName, "JSON is empty or null");
                }

                return value;
            }
            catch (JsonException ex)
            {
                throw new ContractException(sourceName, ex.Message);
            }
        }

        public static string Save<T>(T value)
        {
            return JsonConvert.SerializeObject(value, SaveSettings);
        }

        /// <summary>The same JSON as <see cref="Save{T}"/> without indentation (for storage; loads with <see cref="Load{T}"/>).</summary>
        public static string SaveCompact<T>(T value)
        {
            return JsonConvert.SerializeObject(value, Formatting.None, SaveSettings);
        }
    }
}
