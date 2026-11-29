using PlainBytes.LiteDB.Engine;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace PlainBytes.LiteDB
{
    public class BsonDocument : BsonValue, IDictionary<string, BsonValue>
    {
        /// <summary>
        /// Same instance as base RawValue, typed to avoid casts and interface dispatch in hot paths
        /// </summary>
        private readonly Dictionary<string, BsonValue> _dict;

        public BsonDocument()
            : this(new Dictionary<string, BsonValue>(StringComparer.OrdinalIgnoreCase))
        {
        }

        private BsonDocument(Dictionary<string, BsonValue> dict)
            : base(BsonType.Document, dict)
        {
            _dict = dict;
        }

        public BsonDocument(ConcurrentDictionary<string, BsonValue> dict)
            : this()
        {
            if (dict == null) throw new ArgumentNullException(nameof(dict));

            foreach(var element in dict)
            {
                this.Add(element);
            }
        }

        public BsonDocument(IDictionary<string, BsonValue> dict)
            : this()
        {
            if (dict == null) throw new ArgumentNullException(nameof(dict));

            foreach (var element in dict)
            {
                this.Add(element);
            }
        }

        public new IDictionary<string, BsonValue> RawValue => _dict;

        /// <summary>
        /// Get/Set position of this document inside database. It's filled when used in Find operation.
        /// </summary>
        internal PageAddress RawId { get; set; } = PageAddress.Empty;

        /// <summary>
        /// Get/Set a field for document. Fields are case sensitive
        /// </summary>
        public override BsonValue this[string key]
        {
            get
            {
                return _dict.TryGetValue(key, out var value) ? value : BsonValue.Null;
            }
            set
            {
                _dict[key] = value ?? BsonValue.Null;
            }
        }

        #region CompareTo

        public override int CompareTo(BsonValue other)
        {
            // if types are different, returns sort type order
            if (other.Type != BsonType.Document) return this.Type.CompareTo(other.Type);

            var thisLength = _dict.Count;

            var otherDoc = other.AsDocument;
            var otherLength = otherDoc.Count;

            var result = 0;
            var i = 0;
            var stop = Math.Min(thisLength, otherLength);

            // compare values in this document key order (values of other document are looked up by the same key)
            using (var e = _dict.GetEnumerator())
            {
                for (; 0 == result && i < stop && e.MoveNext(); i++)
                    result = e.Current.Value.CompareTo(otherDoc[e.Current.Key]);
            }

            // are different
            if (result != 0) return result;

            // test keys length to check which is bigger
            if (i == thisLength) return i == otherLength ? 0 : -1;

            return 1;
        }

        #endregion

        #region IDictionary

        public ICollection<string> Keys => _dict.Keys;

        public ICollection<BsonValue> Values => _dict.Values;

        public int Count => _dict.Count;

        public bool IsReadOnly => false;

        public bool ContainsKey(string key) => _dict.ContainsKey(key);

        /// <summary>
        /// Get all document elements - Return "_id" as first of all (if exists)
        /// </summary>
        public IEnumerable<KeyValuePair<string, BsonValue>> GetElements()
        {
            // note: "_id" lookup is case-insensitive while the exclusion below is ordinal (kept for compatibility)
            if (_dict.TryGetValue("_id", out var id))
            {
                yield return new KeyValuePair<string, BsonValue>("_id", id);
            }

            foreach (var item in _dict)
            {
                if (item.Key != "_id") yield return item;
            }
        }

        public void Add(string key, BsonValue value) => _dict.Add(key, value ?? BsonValue.Null);

        public bool Remove(string key) => _dict.Remove(key);

        public void Clear() => _dict.Clear();

        public bool TryGetValue(string key, out BsonValue value) => _dict.TryGetValue(key, out value);

        public void Add(KeyValuePair<string, BsonValue> item) => this.Add(item.Key, item.Value);

        public bool Contains(KeyValuePair<string, BsonValue> item) => this.RawValue.Contains(item);

        public bool Remove(KeyValuePair<string, BsonValue> item) => this.Remove(item.Key);

        public IEnumerator<KeyValuePair<string, BsonValue>> GetEnumerator() => this.RawValue.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => this.RawValue.GetEnumerator();

        public void CopyTo(KeyValuePair<string, BsonValue>[] array, int arrayIndex)
        {
            ((ICollection<KeyValuePair<string, BsonValue>>)this.RawValue).CopyTo(array, arrayIndex);
        }

        public void CopyTo(BsonDocument other)
        {
            foreach(var element in this)
            {
                other[element.Key] = element.Value;
            }
        }

        #endregion

        private int _length = 0;

        internal override int GetBytesCount(bool recalc)
        {
            if (recalc == false && _length > 0) return _length;

            var length = 5;

            foreach (var element in _dict)
            {
                length += this.GetBytesCountElement(element.Key, element.Value);
            }

            return _length = length;
        }
    }
}
