using DoctorX.Desktop.Services;
using DoctorX.Desktop.ViewModels;
using DoctorX.Shared.Constants;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DoctorX.Tests;

[TestClass]
public class SafetyAndValidationTests
{
    [TestMethod]
    public void WelcomeViewModel_ShouldValidateEmailAndPassword_WithoutFakingLogin()
    {
        bool entered = false;
        var vm = new WelcomeViewModel(new LocalizationService(), () => entered = true);

        vm.Email = "invalid-email";
        vm.Password = "weak";
        vm.SubmitAuthCommand.Execute(null);

        Assert.IsTrue(vm.IsStatusError);
        Assert.IsFalse(entered);

        vm.Email = "student@example.org";
        vm.Password = "StrongPass1";
        vm.SubmitAuthCommand.Execute(null);

        Assert.IsFalse(vm.IsStatusError);
        Assert.IsFalse(entered, "Must not bypass into workspace pretending backend login succeeded.");
        StringAssert.Contains(vm.StatusMessage, "Phase 3");
    }

    [TestMethod]
    public void EmergencyCatalog_ShouldDetectRedFlagsImmediately()
    {
        var flags = EmergencyGuidanceCatalog.DetectRedFlags("I have severe chest pain and difficulty breathing");
        Assert.IsGreaterThanOrEqualTo(2, flags.Count);
    }

    [TestMethod]
    public void AiChatViewModel_ShouldTriggerEmergencyCallback_OnRedFlagMessage()
    {
        bool emergencyTriggered = false;
        var chat = new AiChatViewModel(() => emergencyTriggered = true);

        chat.DraftMessage = "My father has difficulty breathing";
        chat.SendMessageCommand.Execute(null);

        Assert.IsTrue(emergencyTriggered);
        Assert.IsTrue(chat.Messages.Any(m => m.IsSystemWarning));
    }

    [TestMethod]
    public void SymptomCheckerViewModel_ShouldFlagEmergencyAndBlockRoutineStepAdvance()
    {
        bool emergencyTriggered = false;
        var checker = new SymptomCheckerViewModel(() => emergencyTriggered = true);

        checker.SymptomDescription = "Sudden chest pain";
        Assert.IsTrue(checker.HasEmergencyFlag);

        checker.NextStepCommand.Execute(null);
        Assert.IsTrue(emergencyTriggered);
        Assert.AreEqual(1, checker.CurrentStep);
    }
}
