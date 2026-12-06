using System.Collections.Generic;
using CutsceneDirector.Runtime.Core;
using UnityEngine.Playables;

namespace CutsceneDirector.Runtime.Timeline
{
    /// <summary>
    /// Associates active <see cref="PlayableDirector"/> instances with their <see cref="CutsceneContext"/>
    /// so custom Timeline PlayableBehaviours can access presenters and flow services without global singletons.
    /// </summary>
    public static class CutsceneGraphContextRegistry
    {
        private static readonly Dictionary<PlayableDirector, CutsceneContext> Contexts =
            new Dictionary<PlayableDirector, CutsceneContext>();

        public static void Bind(PlayableDirector director, CutsceneContext context)
        {
            if (director == null)
            {
                return;
            }

            if (context == null)
            {
                Contexts.Remove(director);
            }
            else
            {
                Contexts[director] = context;
            }
        }

        public static void Unbind(PlayableDirector director)
        {
            if (director != null)
            {
                Contexts.Remove(director);
            }
        }

        public static CutsceneContext Resolve(Playable playable)
        {
            if (!playable.IsValid())
            {
                return null;
            }

            PlayableGraph graph = playable.GetGraph();
            if (!graph.IsValid())
            {
                return null;
            }

            PlayableDirector director = graph.GetResolver() as PlayableDirector;
            if (director == null)
            {
                return null;
            }

            return Contexts.TryGetValue(director, out CutsceneContext context) ? context : null;
        }
    }
}
