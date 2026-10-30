using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsFinder.Core.LyricTypes;

public interface ILineTranslator
{
    Task<IReadOnlyList<string>> TranslateAsync(
        IReadOnlyList<string> lines,
        string targetLanguage,
        CancellationToken cancellationToken = default);
}
