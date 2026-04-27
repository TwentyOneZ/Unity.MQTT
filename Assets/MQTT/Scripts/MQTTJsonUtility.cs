using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MQTT
{
    public static class MQTTJsonUtility
    {
        public static string BuildJson(MQTTFeatureData[] features)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append('{');

            bool firstFeature = true;
            if (features != null)
            {
                for (int i = 0; i < features.Length; i++)
                {
                    MQTTFeatureData feature = features[i];
                    if (feature == null || string.IsNullOrWhiteSpace(feature.FeatureName))
                    {
                        continue;
                    }

                    if (!firstFeature)
                    {
                        builder.Append(',');
                    }

                    firstFeature = false;
                    AppendQuoted(builder, feature.FeatureName);
                    builder.Append(':');
                    AppendFeatureValue(builder, feature);
                }
            }

            builder.Append('}');
            return builder.ToString();
        }

        public static bool TryParseFeatureCollection(string json, MQTTFeatureData[] expectedFeatures, out MQTTFeatureCollection collection)
        {
            collection = new MQTTFeatureCollection();
            if (string.IsNullOrWhiteSpace(json))
            {
                collection.Features = expectedFeatures ?? Array.Empty<MQTTFeatureData>();
                return false;
            }

            try
            {
                JsonParser parser = new JsonParser(json);
                object root = parser.ParseValue();
                if (root is Dictionary<string, object> rootObject)
                {
                    collection.Features = ConvertToFeatures(rootObject, expectedFeatures);
                    return true;
                }
            }
            catch
            {
            }

            collection.Features = expectedFeatures ?? Array.Empty<MQTTFeatureData>();
            return false;
        }

        private static void AppendFeatureValue(StringBuilder builder, MQTTFeatureData feature)
        {
            MQTTPropertyData[] properties = feature.Properties ?? Array.Empty<MQTTPropertyData>();
            if (properties.Length == 1 && string.Equals(properties[0].Name, feature.FeatureName, StringComparison.Ordinal))
            {
                AppendPrimitive(builder, properties[0].Value);
                return;
            }

            builder.Append('{');
            bool firstProperty = true;

            for (int i = 0; i < properties.Length; i++)
            {
                MQTTPropertyData property = properties[i];
                if (property == null || string.IsNullOrWhiteSpace(property.Name))
                {
                    continue;
                }

                if (!firstProperty)
                {
                    builder.Append(',');
                }

                firstProperty = false;
                AppendQuoted(builder, property.Name);
                builder.Append(':');
                AppendPrimitive(builder, property.Value);
            }

            builder.Append('}');
        }

        private static void AppendPrimitive(StringBuilder builder, string rawValue)
        {
            string value = rawValue ?? string.Empty;
            string trimmed = value.Trim();

            if (string.Equals(trimmed, "null", StringComparison.OrdinalIgnoreCase))
            {
                builder.Append("null");
                return;
            }

            if (bool.TryParse(trimmed, out bool boolValue))
            {
                builder.Append(boolValue ? "true" : "false");
                return;
            }

            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double numberValue))
            {
                builder.Append(numberValue.ToString("R", CultureInfo.InvariantCulture));
                return;
            }

            AppendQuoted(builder, value);
        }

        private static void AppendQuoted(StringBuilder builder, string value)
        {
            builder.Append('"');

            string safeValue = value ?? string.Empty;
            for (int i = 0; i < safeValue.Length; i++)
            {
                char c = safeValue[i];
                switch (c)
                {
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\b':
                        builder.Append("\\b");
                        break;
                    case '\f':
                        builder.Append("\\f");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (c < 32)
                        {
                            builder.Append("\\u");
                            builder.Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            builder.Append(c);
                        }
                        break;
                }
            }

            builder.Append('"');
        }

        private static MQTTFeatureData[] ConvertToFeatures(Dictionary<string, object> rootObject, MQTTFeatureData[] expectedFeatures)
        {
            List<MQTTFeatureData> results = new List<MQTTFeatureData>();
            HashSet<string> addedFeatures = new HashSet<string>(StringComparer.Ordinal);

            if (expectedFeatures != null)
            {
                for (int i = 0; i < expectedFeatures.Length; i++)
                {
                    MQTTFeatureData expectedFeature = expectedFeatures[i];
                    if (expectedFeature == null || string.IsNullOrWhiteSpace(expectedFeature.FeatureName))
                    {
                        continue;
                    }

                    addedFeatures.Add(expectedFeature.FeatureName);
                    rootObject.TryGetValue(expectedFeature.FeatureName, out object value);
                    results.Add(BuildFeature(expectedFeature.FeatureName, value, expectedFeature.Properties));
                }
            }

            foreach (KeyValuePair<string, object> pair in rootObject)
            {
                if (addedFeatures.Contains(pair.Key))
                {
                    continue;
                }

                results.Add(BuildFeature(pair.Key, pair.Value, null));
            }

            return results.ToArray();
        }

        private static MQTTFeatureData BuildFeature(string featureName, object rawValue, MQTTPropertyData[] expectedProperties)
        {
            MQTTFeatureData feature = new MQTTFeatureData();
            feature.FeatureName = featureName;

            if (rawValue is Dictionary<string, object> objectValue)
            {
                feature.Properties = BuildObjectProperties(objectValue, expectedProperties);
            }
            else
            {
                string propertyName = ResolveSinglePropertyName(featureName, expectedProperties);
                feature.Properties = new[]
                {
                    new MQTTPropertyData
                    {
                        Name = propertyName,
                        Value = ConvertValueToString(rawValue)
                    }
                };
            }

            return feature;
        }

        private static MQTTPropertyData[] BuildObjectProperties(Dictionary<string, object> objectValue, MQTTPropertyData[] expectedProperties)
        {
            List<MQTTPropertyData> properties = new List<MQTTPropertyData>();
            HashSet<string> addedProperties = new HashSet<string>(StringComparer.Ordinal);

            if (expectedProperties != null)
            {
                for (int i = 0; i < expectedProperties.Length; i++)
                {
                    MQTTPropertyData expectedProperty = expectedProperties[i];
                    if (expectedProperty == null || string.IsNullOrWhiteSpace(expectedProperty.Name))
                    {
                        continue;
                    }

                    addedProperties.Add(expectedProperty.Name);
                    objectValue.TryGetValue(expectedProperty.Name, out object value);
                    properties.Add(new MQTTPropertyData
                    {
                        Name = expectedProperty.Name,
                        Value = ConvertValueToString(value)
                    });
                }
            }

            foreach (KeyValuePair<string, object> pair in objectValue)
            {
                if (addedProperties.Contains(pair.Key))
                {
                    continue;
                }

                properties.Add(new MQTTPropertyData
                {
                    Name = pair.Key,
                    Value = ConvertValueToString(pair.Value)
                });
            }

            return properties.ToArray();
        }

        private static string ResolveSinglePropertyName(string featureName, MQTTPropertyData[] expectedProperties)
        {
            if (expectedProperties != null)
            {
                for (int i = 0; i < expectedProperties.Length; i++)
                {
                    MQTTPropertyData property = expectedProperties[i];
                    if (property != null && !string.IsNullOrWhiteSpace(property.Name))
                    {
                        return property.Name;
                    }
                }
            }

            return featureName;
        }

        private static string ConvertValueToString(object value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            if (value is string stringValue)
            {
                return stringValue;
            }

            if (value is bool boolValue)
            {
                return boolValue ? "true" : "false";
            }

            if (value is double doubleValue)
            {
                return doubleValue.ToString("R", CultureInfo.InvariantCulture);
            }

            if (value is Dictionary<string, object> nestedObject)
            {
                return BuildCompactObjectString(nestedObject);
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static string BuildCompactObjectString(Dictionary<string, object> objectValue)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append('{');

            bool first = true;
            foreach (KeyValuePair<string, object> pair in objectValue)
            {
                if (!first)
                {
                    builder.Append(',');
                }

                first = false;
                AppendQuoted(builder, pair.Key);
                builder.Append(':');

                if (pair.Value is Dictionary<string, object> nested)
                {
                    builder.Append(BuildCompactObjectString(nested));
                }
                else
                {
                    AppendPrimitive(builder, ConvertValueToString(pair.Value));
                }
            }

            builder.Append('}');
            return builder.ToString();
        }

        private sealed class JsonParser
        {
            private readonly string json;
            private int index;

            public JsonParser(string json)
            {
                this.json = json;
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (index >= json.Length)
                {
                    return null;
                }

                char c = json[index];
                switch (c)
                {
                    case '{':
                        return ParseObject();
                    case '"':
                        return ParseString();
                    case 't':
                    case 'f':
                        return ParseBoolean();
                    case 'n':
                        ParseNull();
                        return null;
                    default:
                        if (c == '-' || char.IsDigit(c))
                        {
                            return ParseNumber();
                        }

                        throw new FormatException("Token JSON invalido.");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                Dictionary<string, object> result = new Dictionary<string, object>(StringComparer.Ordinal);
                index++;
                SkipWhitespace();

                if (Match('}'))
                {
                    index++;
                    return result;
                }

                while (index < json.Length)
                {
                    SkipWhitespace();
                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    object value = ParseValue();
                    result[key] = value;
                    SkipWhitespace();

                    if (Match(','))
                    {
                        index++;
                        continue;
                    }

                    if (Match('}'))
                    {
                        index++;
                        return result;
                    }

                    throw new FormatException("Objeto JSON invalido.");
                }

                throw new FormatException("Objeto JSON nao finalizado.");
            }

            private string ParseString()
            {
                Expect('"');
                StringBuilder builder = new StringBuilder();

                while (index < json.Length)
                {
                    char c = json[index++];
                    if (c == '"')
                    {
                        return builder.ToString();
                    }

                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (index >= json.Length)
                    {
                        throw new FormatException("Escape JSON invalido.");
                    }

                    char escape = json[index++];
                    switch (escape)
                    {
                        case '"':
                            builder.Append('"');
                            break;
                        case '\\':
                            builder.Append('\\');
                            break;
                        case '/':
                            builder.Append('/');
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'u':
                            builder.Append(ParseUnicodeChar());
                            break;
                        default:
                            throw new FormatException("Escape JSON desconhecido.");
                    }
                }

                throw new FormatException("String JSON nao finalizada.");
            }

            private char ParseUnicodeChar()
            {
                if (index + 4 > json.Length)
                {
                    throw new FormatException("Unicode JSON invalido.");
                }

                string hex = json.Substring(index, 4);
                index += 4;
                return (char)Convert.ToInt32(hex, 16);
            }

            private bool ParseBoolean()
            {
                if (StartsWith("true"))
                {
                    index += 4;
                    return true;
                }

                if (StartsWith("false"))
                {
                    index += 5;
                    return false;
                }

                throw new FormatException("Boolean JSON invalido.");
            }

            private void ParseNull()
            {
                if (!StartsWith("null"))
                {
                    throw new FormatException("Valor null JSON invalido.");
                }

                index += 4;
            }

            private double ParseNumber()
            {
                int start = index;

                if (json[index] == '-')
                {
                    index++;
                }

                while (index < json.Length && char.IsDigit(json[index]))
                {
                    index++;
                }

                if (index < json.Length && json[index] == '.')
                {
                    index++;
                    while (index < json.Length && char.IsDigit(json[index]))
                    {
                        index++;
                    }
                }

                if (index < json.Length && (json[index] == 'e' || json[index] == 'E'))
                {
                    index++;
                    if (index < json.Length && (json[index] == '+' || json[index] == '-'))
                    {
                        index++;
                    }

                    while (index < json.Length && char.IsDigit(json[index]))
                    {
                        index++;
                    }
                }

                string number = json.Substring(start, index - start);
                return double.Parse(number, CultureInfo.InvariantCulture);
            }

            private void SkipWhitespace()
            {
                while (index < json.Length && char.IsWhiteSpace(json[index]))
                {
                    index++;
                }
            }

            private void Expect(char expected)
            {
                SkipWhitespace();
                if (index >= json.Length || json[index] != expected)
                {
                    throw new FormatException($"Era esperado '{expected}'.");
                }

                index++;
            }

            private bool Match(char value)
            {
                SkipWhitespace();
                return index < json.Length && json[index] == value;
            }

            private bool StartsWith(string value)
            {
                if (index + value.Length > json.Length)
                {
                    return false;
                }

                for (int i = 0; i < value.Length; i++)
                {
                    if (json[index + i] != value[i])
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
