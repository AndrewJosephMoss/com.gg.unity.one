namespace GG.Unity.Advertisement
{
    /// <summary>
    /// A kind of ad, such as banners, that <see cref="AdsManager"/> starts and keeps in step with
    /// the player's consent. It finds every component that implements this on its own GameObject.
    ///
    /// Only AdsManager should call these methods, so implement them explicitly: then they don't
    /// show up on the class that games use.
    /// </summary>
    public interface IAdFormat
    {
        /// <summary>The SDK is ready. Called once; nothing may be requested before it.</summary>
        void Initialise();

        /// <summary>
        /// Stop requesting ads while the SDK doesn't have the player's current consent choice, or
        /// while ads aren't allowed. Ending it requests the ads that are needed. Can be called
        /// before <see cref="Initialise"/>.
        /// </summary>
        void SetSuspended(bool suspended);

        /// <summary>
        /// Throw away ads that were requested under an earlier consent choice and, unless
        /// suspended, request new ones. A full-screen ad that is showing can finish.
        /// </summary>
        void DiscardLoadedAds();
    }
}
