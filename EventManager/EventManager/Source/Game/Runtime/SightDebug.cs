using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// The editor-play sight overlay behind <c>debug sight &lt;n&gt;</c> /
    /// <c>debug sight &lt;n&gt; post &lt;thing&gt; by &lt;n&gt;</c> / <c>debug post &lt;thing&gt; by &lt;n&gt;</c>.
    ///
    /// A per-actor switch, so one enemy can be watched while the rest of the level stays clean. It
    /// only remembers what the sheet asked for — the drawing is the bridge's job
    /// (<see cref="FlaxActions"/>), and only while the editor is playing, because Flax's
    /// <c>DebugDraw</c> is a debug-build facility. Keeping the state here means the words can be
    /// tested without the engine, the same split <see cref="Wanderer"/> uses.
    ///
    /// Nothing in the game reads it: an overlay is invisible to gameplay and costs one dictionary
    /// entry per debugged enemy.
    /// </summary>
    public class SightDebug
    {
        /// <summary>What one actor's overlay shows. A zero radius switches that part off.</summary>
        public class Overlay
        {
            /// <summary>The sight ring radius in centimetres; 0 = no ring and no sight ray.</summary>
            public double SightRadius;
            /// <summary>The guard-post the leash ring is centred on, or null for none.</summary>
            public object Post;
            /// <summary>The leash radius in centimetres; 0 = no post ring.</summary>
            public double PostRadius;

            public bool ShowsSight => SightRadius > 0;
            public bool ShowsPost => Post != null && PostRadius > 0;

            /// <summary>
            /// Whether the sight ray is drawn to something <paramref name="distance"/> away: only
            /// while it is inside the ring. A hero across the level would otherwise get a line
            /// running over the whole map, which reads as noise rather than as "this enemy can see
            /// you". The edge counts, matching the <c>distance &lt;= range</c> the sight trigger
            /// itself uses.
            /// </summary>
            public bool ShowsRayTo(double distance) => ShowsSight && distance <= SightRadius;
        }

        private readonly Dictionary<object, Overlay> actors = new Dictionary<object, Overlay>();

        /// <summary>
        /// Writes one actor's overlay. Both parts zero (or a null post) means "nothing to draw",
        /// which clears the entry instead of leaving an invisible one behind.
        /// </summary>
        public void Set(object actor, double sightRadius, object post, double postRadius)
        {
            if (actor == null)
                return;
            if (sightRadius <= 0 && (post == null || postRadius <= 0))
            {
                actors.Remove(actor);
                return;
            }
            actors[actor] = new Overlay
            {
                SightRadius = sightRadius > 0 ? sightRadius : 0,
                Post = post,
                PostRadius = postRadius > 0 ? postRadius : 0,
            };
        }

        public bool TryGet(object actor, out Overlay overlay)
        {
            overlay = null;
            return actor != null && actors.TryGetValue(actor, out overlay);
        }

        public bool IsShowing(object actor)
        {
            return TryGet(actor, out _);
        }

        /// <summary><c>debug off</c>: drops this actor's overlay.</summary>
        public void Clear(object actor)
        {
            if (actor != null)
                actors.Remove(actor);
        }

        /// <summary>Every actor with an overlay (the bridge draws them each tick).</summary>
        public List<object> ActiveActors()
        {
            return new List<object>(actors.Keys);
        }

        /// <summary>A scene restart, or a test's clean slate.</summary>
        public void ClearAll()
        {
            actors.Clear();
        }
    }
}
