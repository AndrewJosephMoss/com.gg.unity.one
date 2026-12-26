using Unity.Properties;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>The data source for About.uxml. CreateProperty makes a property visible to data binding.</summary>
    public sealed class AboutPage
    {
        [CreateProperty]
        public string Title { get; set; }

        [CreateProperty]
        public string Body { get; set; }
    }
}
