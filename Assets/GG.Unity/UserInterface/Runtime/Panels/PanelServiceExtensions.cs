using System.Threading;
using System.Threading.Tasks;

namespace GG.Unity.UserInterface.Panels
{
    public static class PanelServiceExtensions
    {
        /// <summary>
        /// Open a typed panel and wait for its answer. Behaves like <see cref="IPanelService.OpenAsync{T}"/>, with
        /// both types taken from the definition.
        /// </summary>
        /// <remarks>
        /// Returns default if the player dismissed the panel. To tell that apart from an answer, name a nullable
        /// type: <c>OpenAsync&lt;bool?&gt;(definition, args)</c>.
        /// </remarks>
        public static Task<TResult> OpenAsync<TArgs, TResult>(
            this IPanelService service,
            PanelDefinition<TArgs, TResult> definition,
            TArgs args = default,
            CancellationToken cancellationToken = default
        ) => service.OpenAsync<TResult>(definition, args, cancellationToken);
    }
}
