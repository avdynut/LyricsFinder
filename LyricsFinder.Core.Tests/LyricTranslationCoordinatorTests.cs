using LyricsFinder.Core.LyricTypes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LyricsFinder.Core.Tests;

[TestClass]
public class LyricTranslationCoordinatorTests
{
    [TestMethod]
    public void TryZip_ReturnsNull_WhenLineCountsDiffer()
    {
        var zipped = LyricTranslationAligner.TryZip(
            new[] { "one", "two" },
            new[] { "uno" });

        Assert.IsNull(zipped);
    }

    [TestMethod]
    public void TryZip_KeepsProviderText_AndLeavesEmptyLinesBlank()
    {
        var zipped = LyricTranslationAligner.TryZip(
            new[] { "one", "two", "three" },
            new[] { "uno", "  ", "tres" });

        CollectionAssert.AreEqual(new[] { "uno", null, "tres" }, zipped);
    }

    [TestMethod]
    public async Task TranslateAsync_UsesProviderLines_AndSkipsMachineTranslation()
    {
        var translator = new FakeLineTranslator();
        var coordinator = new LyricTranslationCoordinator(translator);

        var result = await coordinator.TranslateAsync(
            new[] { "Hello", "World" },
            new[] { "Привет", "Мир" },
            "ru");

        CollectionAssert.AreEqual(new[] { "Привет", "Мир" }, result.ToArray());
        Assert.AreEqual(0, translator.Calls);
    }

    [TestMethod]
    public async Task TranslateAsync_MachineTranslatesEmptyProviderLinesOnly()
    {
        var translator = new FakeLineTranslator(line => "t:" + line);
        var coordinator = new LyricTranslationCoordinator(translator);

        var result = await coordinator.TranslateAsync(
            new[] { "Hello", "gap", "World" },
            new[] { "Привет", "", "Мир" },
            "ru");

        CollectionAssert.AreEqual(new[] { "Привет", "t:gap", "Мир" }, result.ToArray());
        CollectionAssert.AreEqual(new[] { "gap" }, translator.Received.Single().ToArray());
    }

    [TestMethod]
    public async Task TranslateAsync_MachineTranslatesAllLines_WhenProviderCountDiffers()
    {
        var translator = new FakeLineTranslator(line => "t:" + line);
        var coordinator = new LyricTranslationCoordinator(translator);

        var result = await coordinator.TranslateAsync(
            new[] { "Hello", "World" },
            new[] { "Привет" },
            "ru");

        CollectionAssert.AreEqual(new[] { "t:Hello", "t:World" }, result.ToArray());
        CollectionAssert.AreEqual(new[] { "Hello", "World" }, translator.Received.Single().ToArray());
    }

    [TestMethod]
    public async Task TranslateAsync_HidesTranslationThatMatchesTheOriginal()
    {
        var translator = new FakeLineTranslator(line => line);
        var coordinator = new LyricTranslationCoordinator(translator);

        var result = await coordinator.TranslateAsync(
            new[] { "Hello", "" },
            providerLines: null,
            "en");

        CollectionAssert.AreEqual(new string[] { null, null }, result.ToArray());
        CollectionAssert.AreEqual(new[] { "Hello" }, translator.Received.Single().ToArray());
    }

    private sealed class FakeLineTranslator : ILineTranslator
    {
        private readonly Func<string, string> _translate;

        public FakeLineTranslator(Func<string, string> translate = null)
        {
            _translate = translate ?? (line => line);
        }

        public int Calls { get; private set; }
        public List<IReadOnlyList<string>> Received { get; } = new();

        public Task<IReadOnlyList<string>> TranslateAsync(
            IReadOnlyList<string> lines,
            string targetLanguage,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Received.Add(lines.ToArray());
            IReadOnlyList<string> translated = lines.Select(_translate).ToArray();
            return Task.FromResult(translated);
        }
    }
}
