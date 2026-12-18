using DoctorX.Desktop.Services;
using DoctorX.Shared.Constants;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DoctorX.Tests;

[TestClass]
public class LocalizationTests
{
    [TestMethod]
    public void LanguageCatalog_ShouldContainFivePrimaryLanguagesAndSidamaPlanned()
    {
        Assert.HasCount(5, LanguageCatalog.PrimaryLanguages);
        CollectionAssert.AreEquivalent(
            new[] { "en", "am", "om", "ti", "so" },
            LanguageCatalog.PrimaryLanguages.Select(l => l.Code).ToArray());

        Assert.IsTrue(LanguageCatalog.PlannedLanguages.Any(l => l.Code == "sid"));
    }

    [TestMethod]
    public void LocalizationService_ShouldSwitchAllFiveLanguagesAndFallbackSafely()
    {
        var service = new LocalizationService();
        var observedEvents = new List<string>();
        service.LanguageChanged += (_, lang) => observedEvents.Add(lang.Code);

        foreach (var code in new[] { "am", "om", "ti", "so", "en" })
        {
            service.SetLanguage(code);
            Assert.AreEqual(code, service.CurrentLanguage.Code);
        }

        CollectionAssert.AreEqual(new[] { "am", "om", "ti", "so", "en" }, observedEvents);

        service.SetLanguage("unknown-xyz");
        Assert.AreEqual("en", service.CurrentLanguage.Code);
    }
}
