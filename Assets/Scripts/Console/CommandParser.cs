using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Console
{
    public static class CommandParser
    {
        /// Stage 1: tokenize raw input into name + raw string args
        public static ParseResult Tokenize(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return ParseResult.Fail("Empty input.");

            var tokens = Tokenize_Internal(input.Trim());
            if (tokens.Count == 0)
                return ParseResult.Fail("Empty input.");

            return new ParseResult
            {
                Success = true,
                CommandName = tokens[0].ToLower(),
                RawArgs = tokens.GetRange(1, tokens.Count - 1).ToArray()
            };
        }

        /// Stage 2: coerce raw string args into typed objects matching the command's parameters
        public static bool TryCoerceArgs(
            string[] rawArgs,
            ParameterInfo[] parameters,
            out object[] coerced,
            out string error)
        {
            coerced = null;
            error = null;

            // Handle optional parameters: parameters may have defaults
            var requiredCount = 0;
            foreach (var p in parameters)
                if (!p.HasDefaultValue)
                    requiredCount++;

            if (rawArgs.Length < requiredCount)
            {
                error = $"Expected at least {requiredCount} argument(s), got {rawArgs.Length}.";
                return false;
            }

            if (rawArgs.Length > parameters.Length)
            {
                error = $"Too many arguments: expected {parameters.Length}, got {rawArgs.Length}.";
                return false;
            }

            coerced = new object[parameters.Length];

            for (var i = 0; i < parameters.Length; i++)
            {
                if (i >= rawArgs.Length)
                {
                    // Fill in default values for optional parameters
                    coerced[i] = parameters[i].DefaultValue;
                    continue;
                }

                if (!TryConvert(rawArgs[i], parameters[i].ParameterType, out coerced[i]))
                {
                    error = $"Cannot convert '{rawArgs[i]}' to {parameters[i].ParameterType.Name} " +
                            $"for parameter '{parameters[i].Name}'.";
                    return false;
                }
            }

            return true;
        }

        public static bool IsSupportedType(Type t)
        {
            return t == typeof(int) ||
                   t == typeof(float) ||
                   t == typeof(double) ||
                   t == typeof(bool) ||
                   t == typeof(string) ||
                   t == typeof(Vector3) ||
                   t.IsEnum;
        }

        private static List<string> Tokenize_Internal(string input)
        {
            var tokens = new List<string>();
            var current = new StringBuilder();
            var inQuote = false;

            foreach (var c in input)
            {
                if (c == '"')
                {
                    inQuote = !inQuote;
                    continue;
                }

                if (c == ' ' && !inQuote)
                {
                    if (current.Length > 0)
                    {
                        tokens.Add(current.ToString());
                        current.Clear();
                    }

                    continue;
                }

                current.Append(c);
            }

            if (current.Length > 0)
                tokens.Add(current.ToString());

            return tokens;
        }

        private static bool TryConvert(string raw, Type targetType, out object result)
        {
            result = null;
            try
            {
                if (targetType == typeof(string))
                {
                    result = raw;
                    return true;
                }

                if (targetType == typeof(int))
                {
                    result = int.Parse(raw);
                    return true;
                }

                if (targetType == typeof(float))
                {
                    result = float.Parse(raw);
                    return true;
                }

                if (targetType == typeof(double))
                {
                    result = double.Parse(raw);
                    return true;
                }

                if (targetType == typeof(bool))
                {
                    result = ParseBool(raw);
                    return true;
                }

                if (targetType == typeof(Vector3))
                {
                    result = ParseVector3(raw);
                    return true;
                }

                if (targetType.IsEnum)
                {
                    result = Enum.Parse(targetType, raw, true);
                    return true;
                }
            }
            catch
            {
                /* fall through to return false */
            }

            return false;
        }

        private static bool ParseBool(string raw)
        {
            return raw.ToLower() switch
            {
                "true" or "1" => true,
                "false" or "0" => false,
                _ => throw new FormatException($"Not a valid bool: {raw}")
            };
        }

        /// Accepts "1,2,3" or "1 2 3"
        private static Vector3 ParseVector3(string raw)
        {
            var parts = raw.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3) throw new FormatException();
            return new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
        }

        public class ParseResult
        {
            public bool Success { get; set; }
            public string CommandName { get; set; }
            public string[] RawArgs { get; set; }
            public string Error { get; set; }

            public static ParseResult Fail(string error)
            {
                return new ParseResult { Success = false, Error = error };
            }
        }
    }
}