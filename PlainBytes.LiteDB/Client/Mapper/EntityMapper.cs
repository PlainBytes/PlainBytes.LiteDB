using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;

namespace PlainBytes.LiteDB
{
    /// <summary>
    /// Class to map entity class to BsonDocument
    /// </summary>
    public class EntityMapper
    {
        // Set once the mapper is fully built. Never disposed on purpose: other threads may
        // still be about to wait on it, and Wait() without WaitHandle holds no kernel handle.
        private readonly ManualResetEventSlim _ready;

        /// <summary>
        /// Indicate which Type this entity mapper is
        /// </summary>
        public Type ForType { get; }

        /// <summary>
        /// List all type members that will be mapped to/from BsonDocument
        /// </summary>
        public List<MemberMapper> Members { get; } = new List<MemberMapper>();

        /// <summary>
        /// Indicate which member is _id
        /// </summary>
        public MemberMapper Id => this.Members.SingleOrDefault(x => x.FieldName == "_id");

        /// <summary>
        /// Get/Set a custom ctor function to create new entity instance
        /// </summary>
        public CreateObject CreateInstance { get; set; }

        public EntityMapper(Type forType)
            : this(forType, initialized: true)
        {
        }

        /// <summary>
        /// Kept so code built against the old signature still binds. The token is ignored.
        /// </summary>
        [Obsolete("The initialization token is ignored. Use EntityMapper(Type).")]
        public EntityMapper(Type forType, CancellationToken initializationToken = default)
            : this(forType)
        {
        }

        internal EntityMapper(Type forType, bool initialized)
        {
            _ready = new ManualResetEventSlim(initialized);
            this.ForType = forType;
        }

        /// <summary>
        /// Release the threads waiting in <see cref="WaitForInitialization"/>
        /// </summary>
        internal void MarkInitialized() => _ready.Set();

        /// <summary>
        /// Resolve expression to get member mapped
        /// </summary>
        public MemberMapper GetMember(Expression expr)
        {
            return this.Members.FirstOrDefault(x => x.MemberName == expr.GetPath());
        }

        public void WaitForInitialization()
        {
            if (_ready.IsSet)
            {
                return;
            }

            if (!_ready.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new LiteException(LiteException.ENTITY_INITIALIZATION_FAILED, "Initialization timeout");
            }
        }
    }
}