using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;

namespace INSPEC.Json
{
    // Small Json.NET-LINQ compatibility layer backed by the .NET Framework
    // JavaScriptSerializer. This removes the external Newtonsoft.Json dependency
    // while keeping the existing INSPEC object-walking code stable.
    public enum JTokenType
    {
        Null,
        Object,
        Array,
        String,
        Integer,
        Float,
        Boolean,
        Date,
        Other
    }

    public class JToken
    {
        internal object ValueObject;

        public virtual JTokenType Type
        {
            get
            {
                if (ValueObject == null) return JTokenType.Null;
                if (ValueObject is JObject) return JTokenType.Object;
                if (ValueObject is JArray) return JTokenType.Array;
                if (ValueObject is string || ValueObject is char) return JTokenType.String;
                if (ValueObject is bool) return JTokenType.Boolean;
                if (ValueObject is DateTime || ValueObject is DateTimeOffset) return JTokenType.Date;
                if (ValueObject is decimal || ValueObject is double || ValueObject is float) return JTokenType.Float;
                if (ValueObject is byte || ValueObject is short || ValueObject is int || ValueObject is long ||
                    ValueObject is sbyte || ValueObject is ushort || ValueObject is uint || ValueObject is ulong)
                    return JTokenType.Integer;
                return JTokenType.Other;
            }
        }

        public static JToken FromObject(object value)
        {
            return Wrap(value);
        }

        internal static JToken Wrap(object value)
        {
            if (value == null || value == DBNull.Value)
                return new JToken { ValueObject = null };

            if (value is JToken)
                return (JToken)value;

            if (value is IDictionary<string, object>)
            {
                var obj = new JObject();
                foreach (var pair in (IDictionary<string, object>)value)
                    obj[pair.Key] = Wrap(pair.Value);
                return obj;
            }

            if (value is IDictionary)
            {
                var obj = new JObject();
                foreach (DictionaryEntry pair in (IDictionary)value)
                    obj[Convert.ToString(pair.Key, CultureInfo.InvariantCulture)] = Wrap(pair.Value);
                return obj;
            }

            if (value is IEnumerable && !(value is string) && !(value is byte[]))
            {
                var arr = new JArray();
                foreach (object item in (IEnumerable)value)
                    arr.Add(Wrap(item));
                return arr;
            }

            return new JToken { ValueObject = value };
        }

        internal object ToPlainObject()
        {
            if (ValueObject is JObject)
                return ((JObject)ValueObject).ToPlainObject();
            if (ValueObject is JArray)
                return ((JArray)ValueObject).ToPlainObject();
            return ValueObject;
        }

        public override string ToString()
        {
            if (ValueObject == null) return "";
            if (ValueObject is JObject || ValueObject is JArray)
                return new JavaScriptSerializer().Serialize(ToPlainObject());
            if (ValueObject is DateTime)
                return ((DateTime)ValueObject).ToString("o", CultureInfo.InvariantCulture);
            if (ValueObject is DateTimeOffset)
                return ((DateTimeOffset)ValueObject).ToString("o", CultureInfo.InvariantCulture);
            return Convert.ToString(ValueObject, CultureInfo.InvariantCulture);
        }

        public static implicit operator JToken(string value) { return Wrap(value); }
        public static implicit operator JToken(bool value) { return Wrap(value); }
        public static implicit operator JToken(int value) { return Wrap(value); }
        public static implicit operator JToken(long value) { return Wrap(value); }
        public static implicit operator JToken(DateTime value) { return Wrap(value); }
    }

    public sealed class JProperty
    {
        public string Name { get; private set; }
        public JToken Value { get; private set; }

        internal JProperty(string name, JToken value)
        {
            Name = name;
            Value = value;
        }
    }

    public class JObject : JToken, IEnumerable<JProperty>
    {
        private readonly Dictionary<string, JToken> values =
            new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);

        public JObject()
        {
            ValueObject = this;
        }

        public JToken this[string name]
        {
            get
            {
                JToken value;
                return name != null && values.TryGetValue(name, out value) ? value : null;
            }
            set
            {
                if (name == null) return;
                values[name] = value == null ? Wrap(null) : value;
            }
        }

        public IEnumerable<JProperty> Properties()
        {
            foreach (KeyValuePair<string, JToken> pair in values)
                yield return new JProperty(pair.Key, pair.Value);
        }

        public static JObject Parse(string json)
        {
            object parsed = new JavaScriptSerializer().DeserializeObject(json);
            JObject obj = Wrap(parsed) as JObject;
            if (obj == null) throw new InvalidOperationException("JSON root object is required.");
            return obj;
        }

        internal new object ToPlainObject()
        {
            var dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, JToken> pair in values)
                dict[pair.Key] = pair.Value == null ? null : pair.Value.ToPlainObject();
            return dict;
        }

        IEnumerator<JProperty> IEnumerable<JProperty>.GetEnumerator()
        {
            return Properties().GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return ((IEnumerable<JProperty>)this).GetEnumerator();
        }
    }

    public class JArray : JToken, IEnumerable<JToken>
    {
        private readonly List<JToken> values = new List<JToken>();

        public JArray()
        {
            ValueObject = this;
        }

        public int Count { get { return values.Count; } }

        public JToken this[int index]
        {
            get { return values[index]; }
            set { values[index] = value == null ? Wrap(null) : value; }
        }

        public void Add(JToken value)
        {
            values.Add(value == null ? Wrap(null) : value);
        }

        public static JArray FromObject(object value)
        {
            if (value == null) return new JArray();
            if (value is JArray) return (JArray)value;

            // JavaScriptSerializer handles the anonymous/list/dictionary object graph
            // produced by ASP.NET WebMethods without requiring Newtonsoft.Json.
            string json = new JavaScriptSerializer().Serialize(value);
            object parsed = new JavaScriptSerializer().DeserializeObject(json);
            JArray arr = Wrap(parsed) as JArray;
            if (arr == null) throw new InvalidOperationException("JSON root array is required.");
            return arr;
        }

        internal new object ToPlainObject()
        {
            var list = new List<object>();
            foreach (JToken token in values)
                list.Add(token == null ? null : token.ToPlainObject());
            return list;
        }

        public IEnumerator<JToken> GetEnumerator()
        {
            return values.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
