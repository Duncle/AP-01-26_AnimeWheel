using System.Threading.Tasks;

namespace AnimeWheel.Application
{
    internal sealed class ImportedTextFile
    {
        public string Name { get; }
        public string Text { get; }

        public ImportedTextFile(string name, string text)
        {
            Name = name;
            Text = text;
        }
    }

    internal interface ITextFileExchange
    {
        bool IsAvailable { get; }
        Task<ImportedTextFile> Pick(bool jsonOnly = false, bool txtOnly = false);
        bool Save(string name, string text, bool includeBom);
    }
}
