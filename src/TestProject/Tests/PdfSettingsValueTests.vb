' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class PdfSettingsValueTests

    Private Shared Function LoadFixture(fileName As String, modelNumber As String) As PdfSettingsRecord
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Using patient As New TestPatientScope(modelNumber)
            Dim record As New PdfSettingsRecord(pdfFilePath:=filePath)
            Assert.True(condition:=record.IsValid,
                        userMessage:=$"Failed to parse PDF fixture {fileName}.")
            Return record
        End Using
    End Function

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "Basal 1", 4)>
    <InlineData("TestDataV201.pdf", "MMT-8162", "Normal", 1)>
    <InlineData("TestDataV202.pdf", "MMT-8162", "Normal", 1)>
    Public Sub ActiveBasalRatesAreAvailableToApplication(fileName As String,
                                                         modelNumber As String,
                                                         patternName As String,
                                                         expectedCount As Integer)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim previous As PdfSettingsRecord = CurrentPdf
        Try
            CurrentPdf = record
            Assert.True(condition:=record.IsValid)
            Dim pattern As NamedBasalRecord = record.Basal.NamedBasal(key:=patternName)
            Assert.True(condition:=pattern.IsValid)
            Assert.True(condition:=pattern.Active)
            Dim rates As List(Of BasalRateRecord) = GetActiveBasalRateRecords()
            Assert.Same(expected:=pattern.BasalRates,
                        actual:=rates)
            Assert.Equal(expected:=expectedCount,
                         actual:=rates.Count)
            Assert.All(collection:=rates,
                       action:=Sub(rate As BasalRateRecord)
                                   Assert.True(condition:=rate.IsValid)
                               End Sub)
        Finally
            CurrentPdf = previous
        End Try
    End Sub

    <Fact>
    Public Sub ConfirmedImportReplacesReportButDeclinedImportDoesNot()
        Dim source As String = GetPdfFixturePath(fileName:="Test01.pdf")
        RequirePdfFixture(filePath:=source)
        Dim testDirectory As String = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(format:="N"))
        Directory.CreateDirectory(path:=testDirectory)
        Dim destination As String = Path.Combine(testDirectory, "saved.pdf")
        Try
            File.WriteAllText(path:=destination, contents:="Existing report")
            Using patient As New TestPatientScope(modelNumber:="MMT-1884")
                Dim decline As Func(Of PdfSettingsRecord, Boolean) =
                    Function(report As PdfSettingsRecord)
                        Return False
                    End Function
                Dim result As PdfSettingsRecord =
                    ImportSettingsReport(source,
                                         destination,
                                         confirmReport:=decline)
                Assert.Null([object]:=result)
                Assert.Equal(expected:="Existing report",
                             actual:=File.ReadAllText(path:=destination))
                Assert.Equal(expected:=1,
                             actual:=Directory.GetFiles(path:=testDirectory).Length)

                Dim confirmReport As Func(Of PdfSettingsRecord, Boolean) =
                    Function(report As PdfSettingsRecord)
                        Return True
                    End Function
                result = ImportSettingsReport(source,
                                              destination,
                                              confirmReport)
                Assert.NotNull([object]:=result)
                Assert.True(condition:=result.IsValid)
                Assert.Equal(expected:=File.ReadAllBytes(path:=source),
                             actual:=File.ReadAllBytes(path:=destination))
                Assert.Equal(expected:=1,
                             actual:=Directory.GetFiles(path:=testDirectory).Length)
            End Using
        Finally
            File.Delete(path:=destination)
            Directory.Delete(path:=testDirectory)
        End Try
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "Eynd Pqxdr", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test02.pdf", "Tmqhl Cbpbb", "MiniMed 780G", "MMT-1885")>
    <InlineData("Test03.pdf", "Liis Mogkmhax", "MiniMed 740G", "MMT-1812")>
    <InlineData("Test04.pdf", "Aitba Hklp", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test05.pdf", "Gglxze Ejjj", "MiniMed 780G", "MMT-1885")>
    <InlineData("Test06.pdf", "Jygsn Qrennujf", "MiniMed 780G", "MMT-1886")>
    <InlineData("Test07.pdf", "Wzsbwi Iybklnzqkx", "MiniMed 780G", "MMT-1886")>
    <InlineData("Test08.pdf", "Qxelj Atjf", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test09.pdf", "Oloq Mjrnj", "MiniMed 780G", "MMT-1884")>
    <InlineData("Test10.pdf", "Zvelo Mlgblhzu", "MiniMed 780G", "MMT-1886")>
    <InlineData("TestDataV201.pdf", "NWI147, 693587597", "MiniMed Flex 2", "MMT-8162")>
    <InlineData("TestDataV202.pdf", "UJZ060, 093849372", "MiniMed Flex 2", "MMT-8162")>
    Public Sub FixtureHeaderFieldsMatchBaseline(fileName As String,
                                                expectedUserName As String,
                                                expectedDeviceFamily As String,
                                                expectedDeviceModel As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:=expectedDeviceModel)

        Assert.Equal(expected:=expectedUserName,
                     actual:=record.UserName)
        Assert.Equal(expected:=expectedDeviceFamily,
                     actual:=record.DeviceFamily)
        Assert.Equal(expected:=expectedDeviceModel,
                     actual:=record.DeviceModel)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf", False)>
    <InlineData("TestDataV202.pdf", True)>
    Public Sub FlexReportContainsOnlyReportedBasalNames(fileName As String, hasSick As Boolean)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:="MMT-8162")
        Dim expected As New HashSet(Of String)(Comparer) From {"Normal"}
        If hasSick Then expected.Add(item:="Sick")
        Assert.True(condition:=expected.SetEquals(other:=record.Basal.NamedBasal.Keys))
        Dim filter As Predicate(Of NamedBasalRecord) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active AndAlso pattern.IsValid
            End Function
        Assert.Contains(collection:=record.Basal.NamedBasal.Values,
                        filter)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesCarbohydrateRatio(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:="MMT-8162")
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.Equal(expected:=5.0F,
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Ratio)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesGlucoseUnits(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:="MMT-8162")
        Assert.Equal(expected:="mg/dL",
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
    End Sub

    <Fact>
    Public Sub FlexReportPreservesInactiveSickSchedule()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="TestDataV202.pdf",
                                                      modelNumber:="MMT-8162")
        Dim sick As NamedBasalRecord = record.Basal.NamedBasal(key:="Sick")

        Assert.True(condition:=sick.IsValid)
        Assert.False(condition:=sick.Active)
        Assert.Equal(expected:=2,
                     actual:=sick.BasalRates.Count)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=sick.BasalRates(index:=0).Time)
        Assert.Equal(expected:=1.4F,
                     actual:=sick.BasalRates(index:=0).UnitsPerHr)
        Assert.Equal(expected:=New TimeOnly(hour:=8, minute:=0),
                     actual:=sick.BasalRates(index:=1).Time)
        Assert.Equal(expected:=1.6F,
                     actual:=sick.BasalRates(index:=1).UnitsPerHr)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesSettings(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:="MMT-8162")

        Assert.True(condition:=record.IsValid)
        Assert.True(condition:=record.IsFlex)
        Assert.Equal(expected:=2.0F,
                     actual:=record.Basal.MaximumBasalRate)
        Dim normal As NamedBasalRecord = record.Basal.NamedBasal(key:="Normal")
        Assert.True(condition:=normal.IsValid)
        Assert.True(condition:=normal.Active)

        Dim predicate As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active
            End Function
        Assert.Single(collection:=record.Basal.NamedBasal.Values.Where(predicate))
        Assert.Single(collection:=normal.BasalRates)
        Assert.True(condition:=normal.BasalRates(index:=0).IsValid)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=normal.BasalRates(index:=0).Time)
        Assert.Equal(expected:=0.8F,
                     actual:=normal.BasalRates(index:=0).UnitsPerHr)
        Assert.Equal(expected:=2.0F,
                     actual:=record.Bolus.BolusWizard.ActiveInsulinTime)
        Assert.Equal(expected:=25.0F,
                     actual:=record.Bolus.BolusWizard.MaximumBolus)
        Assert.Single(collection:=record.Bolus.InsulinSensitivity)
        Assert.Equal(expected:=25.0F,
                     actual:=record.Bolus.InsulinSensitivity(index:=0).Sensitivity)
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
        Assert.Equal(expected:=90.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).Low)
        Assert.Equal(expected:=110.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).High)
        Assert.Equal(expected:="15 U",
                     actual:=record.Reminders.Amount)
        Assert.Equal(expected:="ON",
                     actual:=record.Reminders.SetChange.OnOff)
        Assert.Equal(expected:=TimeSpan.FromDays(value:=3),
                     actual:=record.Reminders.SetChange.Duration)
        Assert.Equal(expected:=2,
                     actual:=record.LowAlerts.LowAlert.Count)
        Assert.Equal(expected:="Day",
                     actual:=record.LowAlerts.LowAlert(index:=0).Name)
        Assert.Equal(expected:="70 mg/dL",
                     actual:=record.LowAlerts.LowAlert(index:=0).LowLimit)
        Assert.Equal(expected:="ON",
                     actual:=record.LowAlerts.LowAlert(index:=0).SuspendBeforeLow)
        Assert.Equal(expected:=2,
                     actual:=record.HighAlerts.HighAlert.Count)
        Assert.Equal(expected:="Day",
                     actual:=record.HighAlerts.HighAlert(index:=0).Name)
        Assert.Equal(expected:="300 mg/dL",
                     actual:=record.HighAlerts.HighAlert(index:=0).HighLimit)
        Assert.Equal(expected:="OFF",
                     actual:=record.Utilities.PumpSounds)
        Assert.Equal(expected:="ON",
                     actual:=record.Utilities.PumpVibrations)
        Assert.Equal(expected:="ON",
                     actual:=record.Utilities.LostCommunication)
        Assert.Equal(expected:="ON",
                     actual:=record.Reminders.LowPumpBattery.OnOff)
        Assert.Equal(expected:=TimeSpan.FromHours(value:=10),
                     actual:=record.Reminders.LowPumpBattery.Duration)
        record.Reminders.LowPumpBattery.IsLessThan.Should().BeTrue()
        Dim dayLow As LowAlertRecord = record.LowAlerts.LowAlert(index:=0)
        Dim nightLow As LowAlertRecord = record.LowAlerts.LowAlert(index:=1)
        Assert.Equal(expected:="OFF",
                     actual:=dayLow.FallAlert)
        Assert.Equal(expected:="OFF",
                     actual:=dayLow.AlertOnLow)
        Assert.Equal(expected:="OFF",
                     actual:=dayLow.AlertBeforeLow)
        Assert.Equal(expected:="20 minutes",
                     actual:=dayLow.SnoozeDuration)
        Assert.Equal(expected:="55 mg/dL",
                     actual:=dayLow.SuspendLimit)
        Assert.Equal(expected:="OFF",
                     actual:=dayLow.AlertForSuspendBeforeLow)
        Assert.Equal(expected:="OFF",
                     actual:=dayLow.SuspendOnLow)
        Assert.Equal(expected:="Night",
                     actual:=nightLow.Name)
        Assert.Equal(expected:="N/A",
                     actual:=nightLow.LowLimit)
        Assert.Equal(expected:="N/A",
                     actual:=nightLow.SuspendBeforeLow)
        Dim dayHigh As HighAlertRecord = record.HighAlerts.HighAlert(index:=0)
        Dim nightHigh As HighAlertRecord = record.HighAlerts.HighAlert(index:=1)
        Assert.Equal(expected:="OFF",
                     actual:=dayHigh.AlertOnHigh)
        Assert.Equal(expected:="OFF",
                     actual:=dayHigh.AlertBeforeHigh)
        Assert.Equal(expected:="OFF",
                     actual:=dayHigh.RiseAlert)
        Assert.Equal(expected:=TimeSpan.Parse(s:="02:00:00"),
                     actual:=dayHigh.SnoozeTime)
        Assert.Equal(expected:="Night",
                     actual:=nightHigh.Name)
        Assert.Equal(expected:="N/A",
                     actual:=nightHigh.HighLimit)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesSmartGuardTarget(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName,
                                                      modelNumber:="MMT-8162")
        Assert.Equal(expected:=90.0F,
                     actual:=record.SmartGuard.Target)
    End Sub

    <Fact>
    Public Sub FlexReportsPreserveBolusIncrements()
        Dim first As PdfSettingsRecord = LoadFixture(fileName:="TestDataV201.pdf",
                                                     modelNumber:="MMT-8162")
        Dim second As PdfSettingsRecord = LoadFixture(fileName:="TestDataV202.pdf",
                                                      modelNumber:="MMT-8162")

        Assert.True(condition:=Single.IsNaN(f:=first.Bolus.EasyBolus.BolusIncrement))
        Assert.Equal(expected:=0.01F,
                     actual:=second.Bolus.EasyBolus.BolusIncrement)
    End Sub

    <Fact>
    Public Sub FlexReportsPreserveDifferentSmartGuardStates()
        Dim first As PdfSettingsRecord = LoadFixture(fileName:="TestDataV201.pdf",
                                                     modelNumber:="MMT-8162")
        Dim second As PdfSettingsRecord = LoadFixture(fileName:="TestDataV202.pdf",
                                                      modelNumber:="MMT-8162")

        Assert.Equal(expected:="--",
                     actual:=first.SmartGuard.SmartGuard)
        Assert.Equal(expected:="--",
                     actual:=first.SmartGuard.AutoCorrection)
        Assert.Equal(expected:="ON",
                     actual:=second.SmartGuard.SmartGuard)
        Assert.Equal(expected:="ON",
                     actual:=second.SmartGuard.AutoCorrection)
    End Sub

    <Fact>
    Public Sub LegacyCommaDecimalReportPreservesAllBolusScheduleRows()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test03.pdf",
                                                      modelNumber:="MMT-1812")
        Dim ratioTimes As TimeOnly() = {
            New TimeOnly(hour:=0, minute:=0), New TimeOnly(hour:=6, minute:=0),
            New TimeOnly(hour:=9, minute:=0), New TimeOnly(hour:=12, minute:=0),
            New TimeOnly(hour:=14, minute:=0), New TimeOnly(hour:=17, minute:=0),
            New TimeOnly(hour:=20, minute:=0)}
        Dim ratios As Single() = {66.0F, 36.0F, 44.0F, 45.0F, 45.0F, 45.0F, 55.0F}
        Dim sensitivityTimes As TimeOnly() = {
            New TimeOnly(hour:=0, minute:=0), New TimeOnly(hour:=6, minute:=0),
            New TimeOnly(hour:=9, minute:=0), New TimeOnly(hour:=11, minute:=30),
            New TimeOnly(hour:=14, minute:=0), New TimeOnly(hour:=17, minute:=0),
            New TimeOnly(hour:=20, minute:=0)}
        Dim sensitivities As Single() = {400.0F, 400.0F, 400.0F, 400.0F, 400.0F, 300.0F, 400.0F}
        Assert.Equal(expected:=ratios.Length,
                     actual:=record.Bolus.DeviceCarbohydrateRatios.Count)
        Assert.Equal(expected:=sensitivities.Length,
                     actual:=record.Bolus.InsulinSensitivity.Count)
        For index As Integer = 0 To ratios.Length - 1
            Assert.True(condition:=record.Bolus.DeviceCarbohydrateRatios(index).IsValid)
            Assert.Equal(expected:=ratioTimes(index),
                         actual:=record.Bolus.DeviceCarbohydrateRatios(index).Time)
            Assert.Equal(expected:=ratios(index),
                         actual:=record.Bolus.DeviceCarbohydrateRatios(index).Ratio)
            Assert.True(condition:=record.Bolus.InsulinSensitivity(index).IsValid)
            Assert.Equal(expected:=sensitivityTimes(index),
                         actual:=record.Bolus.InsulinSensitivity(index).Time)
            Assert.Equal(expected:=sensitivities(index),
                         actual:=record.Bolus.InsulinSensitivity(index).Sensitivity)
        Next
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
    End Sub

    <Fact>
    Public Sub LegacyCommaDecimalReportPreservesPresetTemps()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test03.pdf",
                                                      modelNumber:="MMT-1812")
        Dim highActivity As PresetTempRecord = record.PresetTemp(key:="High Activity")
        Dim temp1 As PresetTempRecord = record.PresetTemp(key:="Temp 1")

        Assert.True(condition:=highActivity.IsValid)
        Assert.NotNull([object]:=highActivity.PresetAmount)
        Assert.False(condition:=highActivity.PresetAmount.TypeIsRate)
        Assert.Equal(expected:=70.0F,
                     actual:=highActivity.PresetAmount.PercentValue)
        Assert.Equal(expected:=TimeSpan.FromHours(2),
                     actual:=highActivity.Duration)
        Assert.True(condition:=temp1.IsValid)
        Assert.NotNull([object]:=temp1.PresetAmount)
        Assert.True(condition:=temp1.PresetAmount.TypeIsRate)
        Assert.Equal(expected:=0.05F,
                     actual:=temp1.PresetAmount.RateValue)
        Assert.Equal(expected:="U/Hr",
                     actual:=temp1.PresetAmount.UnitsValue)
        Assert.Equal(expected:=TimeSpan.FromHours(2),
                     actual:=temp1.Duration)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", 2.0F, 0.025F, "Off", "Off")>
    <InlineData("Test02.pdf", "MMT-1885", 2.25F, 0.025F, "Off", "Off")>
    <InlineData("Test03.pdf", "MMT-1812", 2.0F, 0.025F, "On", "On")>
    <InlineData("Test04.pdf", "MMT-1884", 2.0F, 0.1F, "Off", "Off")>
    <InlineData("Test05.pdf", "MMT-1885", 2.0F, 0.025F, "On", "Off")>
    <InlineData("Test06.pdf", "MMT-1886", 2.0F, 0.025F, "On", "On")>
    <InlineData("Test07.pdf", "MMT-1886", 2.0F, 0.025F, "Off", "Off")>
    <InlineData("Test08.pdf", "MMT-1884", 2.0F, 0.1F, "Off", "Off")>
    <InlineData("Test09.pdf", "MMT-1884", 2.0F, 0.025F, "Off", "Off")>
    <InlineData("Test10.pdf", "MMT-1886", 2.0F, 0.025F, "On", "On")>
    Public Sub LegacyFixtureBolusDeliveryMatchesReports(fileName As String,
                                                        modelNumber As String,
                                                        activeInsulin As Single,
                                                        increment As Single,
                                                        dual As String,
                                                        square As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Assert.Equal(expected:=activeInsulin,
                     actual:=record.Bolus.BolusWizard.ActiveInsulinTime)
        Assert.Equal(expected:=increment,
                     actual:=record.Bolus.EasyBolus.BolusIncrement)
        Assert.Equal(expected:=dual,
                     actual:=record.Bolus.EasyBolus.DualSquare.Dual)
        Assert.Equal(expected:=square,
                     actual:=record.Bolus.EasyBolus.DualSquare.Square)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "mg/dL", 25.0F, 4.5F, 25.0F, 90.0F, 110.0F)>
    <InlineData("Test02.pdf", "MMT-1885", "mmol/L", 10.0F, 11.0F, 20.0F, 6.7F, 7.5F)>
    <InlineData("Test03.pdf", "MMT-1812", "mg/dL", 3.0F, 66.0F, 400.0F, 90.0F, 110.0F)>
    <InlineData("Test04.pdf", "MMT-1884", "mg/dL", 25.0F, 5.0F, 15.0F, 100.0F, 120.0F)>
    <InlineData("Test05.pdf", "MMT-1885", "mmol/L", 10.0F, 23.0F, 5.0F, 6.0F, 6.5F)>
    <InlineData("Test06.pdf", "MMT-1886", "mg/dL", 25.0F, 5.0F, 120.0F, 70.0F, 180.0F)>
    <InlineData("Test07.pdf", "MMT-1886", "mg/dL", 10.0F, 9.6F, 75.0F, 100.0F, 130.0F)>
    <InlineData("Test08.pdf", "MMT-1884", "mg/dL", 25.0F, 2.8F, 30.0F, 120.0F, 150.0F)>
    <InlineData("Test09.pdf", "MMT-1884", "mg/dL", 25.0F, 4.5F, 25.0F, 90.0F, 110.0F)>
    <InlineData("Test10.pdf", "MMT-1886", "mg/dL", 25.0F, 5.0F, 120.0F, 70.0F, 180.0F)>
    Public Sub LegacyFixtureBolusSettingsMatchReports(fileName As String,
                                                      modelNumber As String,
                                                      units As String,
                                                      maximumBolus As Single,
                                                      ratio As Single,
                                                      sensitivity As Single,
                                                      low As Single,
                                                      high As Single)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Assert.Equal(expected:="On",
                     actual:=record.Bolus.BolusWizard.BolusWizard)
        Assert.Equal(expected:=units,
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
        Assert.Equal(expected:=maximumBolus,
                     actual:=record.Bolus.BolusWizard.MaximumBolus)
        Assert.NotEmpty(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.NotEmpty(collection:=record.Bolus.InsulinSensitivity)
        Assert.NotEmpty(collection:=record.Bolus.BloodGlucoseTarget)
        Dim firstRatio As DeviceCarbRatioRecord =
            record.Bolus.DeviceCarbohydrateRatios(index:=0)
        Dim firstSensitivity As InsulinSensitivityRecord =
            record.Bolus.InsulinSensitivity(index:=0)
        Dim firstTarget As BloodGlucoseTargetRecord =
            record.Bolus.BloodGlucoseTarget(index:=0)
        Assert.True(condition:=firstRatio.IsValid)
        Assert.True(condition:=firstSensitivity.IsValid)
        Assert.True(condition:=firstTarget.IsValid)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=firstRatio.Time)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=firstSensitivity.Time)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=firstTarget.Time)
        Assert.Equal(expected:=ratio,
                     actual:=firstRatio.Ratio)
        Assert.Equal(expected:=sensitivity,
                     actual:=firstSensitivity.Sensitivity)
        Assert.Equal(expected:=low,
                     actual:=firstTarget.Low)
        Assert.Equal(expected:=high,
                     actual:=firstTarget.High)
    End Sub

    <Theory>
    <InlineData("Test04.pdf", "MMT-1884", "55.200 U", "00:00=2.3")>
    <InlineData("Test05.pdf", "MMT-1885", "8.800 U", "00:00=0.35;05:00=0.35;16:00=0.4;21:00=0.4")>
    <InlineData("Test06.pdf", "MMT-1886", "13,450 U",
                "00:00=0.575;01:00=0.575;02:00=0.6;03:00=0.625;04:00=0.675;05:00=0.675;" &
                "06:00=0.675;07:00=0.6;08:00=0.525;09:00=0.45;10:00=0.425;11:00=0.375;" &
                "12:00=0.4;13:00=0.4;14:00=0.45;15:00=0.525;16:00=0.6;17:00=0.65;" &
                "18:00=0.625;19:00=0.625;20:00=0.625;21:00=0.6;22:00=0.6;23:00=0.575")>
    <InlineData("Test07.pdf", "MMT-1886", "9.600 U", "00:00=0.4")>
    <InlineData("Test08.pdf", "MMT-1884", "113.450 U",
                "00:00=5.5;02:00=5;04:00=4.5;06:00=4.25;12:00=4;14:00=5.6;" &
                "17:00=4.7;19:00=4;21:00=4.25;22:00=5.75")>
    <InlineData("Test09.pdf", "MMT-1884", "36.300 U", "00:00=1.3;03:00=1.5;12:30=1.7;17:00=1.5")>
    <InlineData("Test10.pdf", "MMT-1886", "13,450 U",
                "00:00=0.575;01:00=0.575;02:00=0.6;03:00=0.625;04:00=0.675;05:00=0.675;" &
                "06:00=0.675;07:00=0.6;08:00=0.525;09:00=0.45;10:00=0.425;11:00=0.375;" &
                "12:00=0.4;13:00=0.4;14:00=0.45;15:00=0.525;16:00=0.6;17:00=0.65;" &
                "18:00=0.625;19:00=0.625;20:00=0.625;21:00=0.6;22:00=0.6;23:00=0.575")>
    Public Sub LegacyFixtureCompleteBasalSchedulesMatchReports(fileName As String,
                                                               modelNumber As String,
                                                               total As String,
                                                               schedule As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim pattern As NamedBasalRecord = record.Basal.NamedBasal(key:="Basal 1")
        Dim rows As String() = schedule.Split(separator:=";"c)
        Assert.True(condition:=pattern.IsValid)
        Assert.True(condition:=pattern.Active)
        Assert.Equal(expected:=total,
                     actual:=pattern.Total24Hour)
        Assert.Equal(expected:=rows.Length,
                     actual:=pattern.BasalRates.Count)
        For index As Integer = 0 To rows.Length - 1
            Dim parts As String() = rows(index).Split(separator:="="c)
            Dim rate As BasalRateRecord = pattern.BasalRates(index)
            Assert.True(condition:=rate.IsValid)
            Assert.Equal(expected:=TimeOnly.ParseExact(s:=parts(0),
                                                       format:="HH:mm",
                                                       provider:=Globalization.CultureInfo.InvariantCulture),
                         actual:=rate.Time)
            Assert.Equal(expected:=Single.Parse(s:=parts(1),
                                                provider:=Globalization.CultureInfo.InvariantCulture),
                         actual:=rate.UnitsPerHr)
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", 1, "165", "True", "True", "mg/dL", "1:00")>
    <InlineData("Test02.pdf", "MMT-1885", 1, "13.8", "True", "False", "mmol/L", "1:00")>
    <InlineData("Test03.pdf", "MMT-1812", 1, "200", "True", "False", "mg/dL", "2:00")>
    <InlineData("Test04.pdf", "MMT-1884", 1, "250", "True", "False", "mg/dL", "1:00")>
    <InlineData("Test05.pdf", "MMT-1885", 1, "15", "True", "False", "mmol/L", "1:00")>
    <InlineData("Test06.pdf", "MMT-1886", 0, "", "", "", "", "")>
    <InlineData("Test07.pdf", "MMT-1886", 1, "180", "True", "False", "mg/dL", "1:00")>
    <InlineData("Test08.pdf", "MMT-1884", 0, "", "", "", "", "")>
    <InlineData("Test09.pdf", "MMT-1884", 3, "165", "False", "True", "mg/dL", "1:00")>
    <InlineData("Test10.pdf", "MMT-1886", 0, "", "", "", "", "")>
    Public Sub LegacyFixtureHighAlertsMatchReports(fileName As String,
                                                   modelNumber As String,
                                                   count As Integer,
                                                   limit As String,
                                                   alertOnHigh As String,
                                                   alertBeforeHigh As String,
                                                   units As String,
                                                   snooze As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim alerts As List(Of HighAlertRecord) = record.HighAlerts.HighAlert
        Assert.Equal(expected:=count,
                     actual:=alerts.Count)
        If count = 0 Then Return
        Dim first As HighAlertRecord = alerts(index:=0)
        Assert.True(condition:=first.IsValid)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=first.Start)
        Assert.Equal(expected:=limit,
                     actual:=first.HighLimit)
        Assert.Equal(expected:=alertOnHigh,
                     actual:=first.AlertOnHigh)
        Assert.Equal(expected:=alertBeforeHigh,
                     actual:=first.AlertBeforeHigh)
        Assert.Equal(expected:=units,
                     actual:=first.ValueUnits)
        Assert.Equal(expected:="On",
                     actual:=first.SnoozeOn)
        Assert.Equal(expected:=TimeSpan.Parse(s:=snooze),
                     actual:=first.SnoozeTime)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", 1, "80", "Before Low", "mg/dL")>
    <InlineData("Test02.pdf", "MMT-1885", 1, "3.8", "Before Low", "mmol/L")>
    <InlineData("Test03.pdf", "MMT-1812", 1, "65", "Before Low", "mg/dL")>
    <InlineData("Test04.pdf", "MMT-1884", 1, "70", "Off", "mg/dL")>
    <InlineData("Test05.pdf", "MMT-1885", 1, "3.8", "Before Low", "mmol/L")>
    <InlineData("Test06.pdf", "MMT-1886", 1, "70", "Off", "mg/dL")>
    <InlineData("Test07.pdf", "MMT-1886", 2, "70", "Before Low", "mg/dL")>
    <InlineData("Test08.pdf", "MMT-1884", 0, "", "", "")>
    <InlineData("Test09.pdf", "MMT-1884", 1, "80", "Before Low", "mg/dL")>
    <InlineData("Test10.pdf", "MMT-1886", 1, "70", "Off", "mg/dL")>
    Public Sub LegacyFixtureLowAlertsMatchReports(fileName As String,
                                                  modelNumber As String,
                                                  count As Integer,
                                                  limit As String,
                                                  suspend As String,
                                                  units As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim alerts As List(Of LowAlertRecord) = record.LowAlerts.LowAlert
        Assert.Equal(expected:=count,
                     actual:=alerts.Count)
        If count = 0 Then Return
        Dim first As LowAlertRecord = alerts(index:=0)
        Assert.True(condition:=first.IsValid)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=first.Start)
        Assert.Equal(expected:=limit,
                     actual:=first.LowLimit)
        Assert.Equal(expected:=suspend,
                     actual:=first.Suspend)
        Assert.Equal(expected:=units,
                     actual:=first.ValueUnits)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", 1, 0)>
    <InlineData("Test02.pdf", "MMT-1885", 1, 0)>
    <InlineData("Test03.pdf", "MMT-1812", 2, 2)>
    <InlineData("Test04.pdf", "MMT-1884", 1, 0)>
    <InlineData("Test05.pdf", "MMT-1885", 1, 0)>
    <InlineData("Test06.pdf", "MMT-1886", 1, 0)>
    <InlineData("Test07.pdf", "MMT-1886", 1, 0)>
    <InlineData("Test08.pdf", "MMT-1884", 1, 0)>
    <InlineData("Test09.pdf", "MMT-1884", 1, 0)>
    <InlineData("Test10.pdf", "MMT-1886", 1, 0)>
    Public Sub LegacyFixturePatternAndPresetCountsMatchReports(fileName As String,
                                                               modelNumber As String,
                                                               validBasalCount As Integer,
                                                               validTempCount As Integer)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim predicate As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord)
                Return pattern.IsValid
            End Function
        Assert.Equal(expected:=validBasalCount,
                     actual:=record.Basal.NamedBasal.Values.Where(predicate).Count())
        Dim predicate1 As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active
            End Function
        Assert.Equal(expected:=1,
                     actual:=record.Basal.NamedBasal.Values.Where(predicate:=predicate1).Count())
        Assert.Equal(expected:=8,
                     actual:=record.PresetBolus.Count)
        Dim predicate2 As Func(Of PresetBolusRecord, Boolean) =
            Function(preset As PresetBolusRecord)
                Return preset.IsValid
            End Function

        Assert.Empty(collection:=record.PresetBolus.Values.Where(predicate:=predicate2))
        Assert.Equal(expected:=8,
                     actual:=record.PresetTemp.Count)
        Dim predicate3 As Func(Of PresetTempRecord, Boolean) =
            Function(preset As PresetTempRecord)
                Return preset.IsValid
            End Function

        Assert.Equal(expected:=validTempCount,
                     actual:=record.PresetTemp.Values.Where(predicate:=predicate3).Count())
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "15 U", "On", 7, "12 Hr", "Auto", 60, "Vibrate", "--")>
    <InlineData("Test02.pdf", "MMT-1885", "20 U", "On", 2, "24 Hr", "Auto", 15, "Audio & Vibrate", "5")>
    <InlineData("Test03.pdf", "MMT-1812", "5 U", "On", 3, "24 Hr", "Auto", 180, "Audio", "3")>
    <InlineData("Test04.pdf", "MMT-1884", "20 U", "Off", 0, "12 Hr", "Auto", 60, "Vibrate", "--")>
    <InlineData("Test05.pdf", "MMT-1885", "20 U", "On", 3, "24 Hr", "1", 60, "Vibrate", "--")>
    <InlineData("Test06.pdf", "MMT-1886", "5 U", "Off", 0, "24 Hr", "Auto", 30, "Audio", "3")>
    <InlineData("Test07.pdf", "MMT-1886", "20 U", "On", 3, "24 Hr", "Auto", 30, "Audio", "3")>
    <InlineData("Test08.pdf", "MMT-1884", "20 U", "Off", 0, "24 Hr", "Auto", 180, "Audio", "5")>
    <InlineData("Test09.pdf", "MMT-1884", "15 U", "On", 7, "12 Hr", "Auto", 60, "Vibrate", "--")>
    <InlineData("Test10.pdf", "MMT-1886", "5 U", "Off", 0, "24 Hr", "Auto", 30, "Audio", "3")>
    Public Sub LegacyFixtureRemindersAndUtilitiesMatchReports(fileName As String,
                                                              modelNumber As String,
                                                              amount As String,
                                                              setChangeState As String,
                                                              setChange As Integer,
                                                              timeFormat As String,
                                                              brightness As String,
                                                              backlightSeconds As Integer,
                                                              audio As String,
                                                              alarmVolume As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Assert.Equal(expected:="Insulin Units",
                     actual:=record.Reminders.LowReservoirWarning)
        Assert.Equal(expected:=amount,
                     actual:=record.Reminders.Amount)
        Assert.Equal(expected:="Off",
                     actual:=record.Reminders.BolusBgCheck)
        Assert.NotNull([object]:=record.Reminders.SetChange)
        Assert.Equal(expected:=setChangeState,
                     actual:=record.Reminders.SetChange.OnOff)
        If setChangeState = "On" Then
            Assert.Equal(expected:=TimeSpan.FromDays(value:=setChange),
                         actual:=record.Reminders.SetChange.Duration)
        End If
        Assert.Equal(expected:="Off",
                     actual:=record.Utilities.BlockMode)
        Assert.Equal(expected:=timeFormat,
                     actual:=record.Utilities.TimeFormat)
        Assert.Equal(expected:=brightness,
                     actual:=record.Utilities.Brightness)
        Assert.Equal(expected:=TimeSpan.FromSeconds(backlightSeconds),
                     actual:=record.Utilities.BackLightTimeout)
        Assert.Equal(expected:=audio,
                     actual:=record.Utilities.AudioOptions)
        Assert.Equal(expected:=alarmVolume,
                     actual:=record.Utilities.AlarmVolume)
        Assert.Equal(expected:=8,
                     actual:=record.Reminders.MissedMealBolus.Count)
        For Each meal As MealStartEndRecord In record.Reminders.MissedMealBolus.Values
            Assert.Equal(expected:="Off",
                         actual:=meal.Start)
            Assert.Equal(expected:="Off",
                         actual:=meal.End)
        Next
        Assert.Equal(expected:=8,
                     actual:=record.Reminders.PersonalReminders.Count)
        For Each reminder As PersonalRemindersRecord In record.Reminders.PersonalReminders.Values
            Assert.Equal(expected:="Off",
                         actual:=reminder.Time)
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "On", "Off", "Off", "Off")>
    <InlineData("Test02.pdf", "MMT-1885", "On", "Off", "Off", "Off")>
    <InlineData("Test03.pdf", "MMT-1812", "On", "On", "On", "0:20")>
    <InlineData("Test04.pdf", "MMT-1884", "On", "Off", "On", "1:00")>
    <InlineData("Test05.pdf", "MMT-1885", "Off", "Off", "Off", "Off")>
    <InlineData("Test06.pdf", "MMT-1886", "On", "Off", "Off", "Off")>
    <InlineData("Test07.pdf", "MMT-1886", "On", "Off", "Off", "Off")>
    <InlineData("Test08.pdf", "MMT-1884", "On", "Off", "Off", "Off")>
    <InlineData("Test09.pdf", "MMT-1884", "On", "Off", "On", "1:00")>
    <InlineData("Test10.pdf", "MMT-1886", "On", "Off", "Off", "Off")>
    Public Sub LegacyFixtureSensorSettingsMatchReports(fileName As String,
                                                       modelNumber As String,
                                                       sensor As String,
                                                       autoCalibration As String,
                                                       calibration As String,
                                                       calibrationTime As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)

        Assert.Equal(expected:=sensor,
                     actual:=record.Sensor.SensorOn)
        Assert.Equal(expected:=autoCalibration,
                     actual:=record.Sensor.AutoCalibration)
        Assert.Equal(expected:=calibration,
                     actual:=record.Sensor.CalibrationReminder)
        Assert.Equal(expected:=calibrationTime,
                     actual:=record.Sensor.CalibrationReminderTime)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", "Basal 1", 4.0F, 1.3F)>
    <InlineData("Test02.pdf", "MMT-1885", "Basal 1", 2.0F, 0.425F)>
    <InlineData("Test03.pdf", "MMT-1812", "Basal 2", 2.0F, 0.025F)>
    <InlineData("Test04.pdf", "MMT-1884", "Basal 1", 2.8F, 2.3F)>
    <InlineData("Test05.pdf", "MMT-1885", "Basal 1", 2.0F, 0.35F)>
    <InlineData("Test06.pdf", "MMT-1886", "Basal 1", 8.0F, 0.575F)>
    <InlineData("Test07.pdf", "MMT-1886", "Basal 1", 2.0F, 0.4F)>
    <InlineData("Test08.pdf", "MMT-1884", "Basal 1", 35.0F, 5.5F)>
    <InlineData("Test09.pdf", "MMT-1884", "Basal 1", 5.0F, 1.3F)>
    <InlineData("Test10.pdf", "MMT-1886", "Basal 1", 8.0F, 0.575F)>
    Public Sub LegacyFixtureSettingsMatchBaseline(fileName As String,
                                                  modelNumber As String,
                                                  activePatternName As String,
                                                  expectedMaximumBasalRate As Single,
                                                  expectedFirstRate As Single)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Dim activePattern As NamedBasalRecord = record.Basal.NamedBasal(key:=activePatternName)

        Assert.False(condition:=record.IsFlex)
        Assert.True(condition:=activePattern.IsValid)
        Assert.True(condition:=activePattern.Active)
        Assert.NotEmpty(collection:=activePattern.BasalRates)
        Assert.Equal(expected:=expectedMaximumBasalRate,
                     actual:=record.Basal.MaximumBasalRate)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=activePattern.BasalRates(index:=0).Time)
        Assert.Equal(expected:=expectedFirstRate,
                     actual:=activePattern.BasalRates(index:=0).UnitsPerHr)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884", 100.0F)>
    <InlineData("Test02.pdf", "MMT-1885", 6.1F)>
    <InlineData("Test04.pdf", "MMT-1884", 120.0F)>
    <InlineData("Test06.pdf", "MMT-1886", 120.0F)>
    <InlineData("Test07.pdf", "MMT-1886", 100.0F)>
    <InlineData("Test08.pdf", "MMT-1884", 120.0F)>
    <InlineData("Test09.pdf", "MMT-1884", 100.0F)>
    <InlineData("Test10.pdf", "MMT-1886", 120.0F)>
    Public Sub LegacyFixtureSmartGuardSettingsMatchReports(fileName As String,
                                                           modelNumber As String,
                                                           target As Single)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)

        Assert.Equal(expected:="On",
                     actual:=record.SmartGuard.SmartGuard)
        Assert.Equal(expected:="On",
                     actual:=record.SmartGuard.AutoCorrection)
        Assert.Equal(expected:=target,
                     actual:=record.SmartGuard.Target)
    End Sub

    <Fact>
    Public Sub LegacyMmolReportPreservesCompleteSchedules()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test02.pdf",
                                                      modelNumber:="MMT-1885")
        Dim basal As NamedBasalRecord = record.Basal.NamedBasal(key:="Basal 1")
        Dim expectedBasal As (Time As TimeOnly, Rate As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 0.425F), (New TimeOnly(hour:=1, minute:=0), 0.4F),
            (New TimeOnly(hour:=2, minute:=0), 0.4F), (New TimeOnly(hour:=3, minute:=0), 0.375F),
            (New TimeOnly(hour:=3, minute:=30), 0.375F), (New TimeOnly(hour:=4, minute:=0), 0.5F),
            (New TimeOnly(hour:=5, minute:=0), 0.3F), (New TimeOnly(hour:=6, minute:=0), 0.45F),
            (New TimeOnly(hour:=7, minute:=0), 0.45F), (New TimeOnly(hour:=8, minute:=0), 0.45F),
            (New TimeOnly(hour:=9, minute:=0), 0.375F), (New TimeOnly(hour:=10, minute:=0), 0.25F),
            (New TimeOnly(hour:=11, minute:=0), 0.25F), (New TimeOnly(hour:=14, minute:=0), 0.45F),
            (New TimeOnly(hour:=15, minute:=0), 0.25F), (New TimeOnly(hour:=17, minute:=0), 0.275F),
            (New TimeOnly(hour:=18, minute:=0), 0.3F), (New TimeOnly(hour:=19, minute:=0), 0.375F),
            (New TimeOnly(hour:=20, minute:=0), 0.425F), (New TimeOnly(hour:=21, minute:=0), 0.425F),
            (New TimeOnly(hour:=22, minute:=0), 0.275F), (New TimeOnly(hour:=23, minute:=0), 0.425F)}
        Dim expectedRatios As (Time As TimeOnly, Ratio As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 11.0F), (New TimeOnly(hour:=11, minute:=0), 20.0F),
            (New TimeOnly(hour:=15, minute:=0), 17.0F)}
        Dim expectedSensitivity As (Time As TimeOnly, Value As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 20.0F), (New TimeOnly(hour:=5, minute:=0), 15.0F),
            (New TimeOnly(hour:=8, minute:=0), 14.0F), (New TimeOnly(hour:=12, minute:=0), 16.0F),
            (New TimeOnly(hour:=14, minute:=0), 14.0F), (New TimeOnly(hour:=17, minute:=30), 12.0F),
            (New TimeOnly(hour:=19, minute:=30), 12.0F), (New TimeOnly(hour:=22, minute:=0), 13.5F)}
        Dim expectedTargets As (Time As TimeOnly, Low As Single, High As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 6.7F, 7.5F), (New TimeOnly(hour:=19, minute:=30), 7.5F, 8.2F),
            (New TimeOnly(hour:=22, minute:=30), 7.5F, 8.2F)}

        Assert.True(condition:=basal.IsValid)
        Assert.True(condition:=basal.Active)
        Assert.Equal(expected:="8.575 U",
                     actual:=basal.Total24Hour)
        Assert.Equal(expected:=expectedBasal.Length,
                     actual:=basal.BasalRates.Count)
        For index As Integer = 0 To expectedBasal.Length - 1
            Assert.True(condition:=basal.BasalRates(index).IsValid)
            Assert.Equal(expected:=expectedBasal(index).Time,
                         actual:=basal.BasalRates(index).Time)
            Assert.Equal(expected:=expectedBasal(index).Rate,
                         actual:=basal.BasalRates(index).UnitsPerHr)
        Next

        Assert.Equal(expected:="mmol/L",
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
        Assert.Equal(expected:=expectedRatios.Length,
                     actual:=record.Bolus.DeviceCarbohydrateRatios.Count)
        For index As Integer = 0 To expectedRatios.Length - 1
            Dim ratio As DeviceCarbRatioRecord = record.Bolus.DeviceCarbohydrateRatios(index)
            Assert.True(condition:=ratio.IsValid)
            Assert.Equal(expected:=expectedRatios(index).Time,
                         actual:=ratio.Time)
            Assert.Equal(expected:=expectedRatios(index).Ratio,
                         actual:=ratio.Ratio)
        Next

        Assert.Equal(expected:=expectedSensitivity.Length,
                     actual:=record.Bolus.InsulinSensitivity.Count)
        For index As Integer = 0 To expectedSensitivity.Length - 1
            Dim sensitivity As InsulinSensitivityRecord = record.Bolus.InsulinSensitivity(index)
            Assert.True(condition:=sensitivity.IsValid)
            Assert.Equal(expected:=expectedSensitivity(index).Time,
                         actual:=sensitivity.Time)
            Assert.Equal(expected:=expectedSensitivity(index).Value,
                         actual:=sensitivity.Sensitivity)
        Next

        Assert.Equal(expected:=expectedTargets.Length,
                     actual:=record.Bolus.BloodGlucoseTarget.Count)
        For index As Integer = 0 To expectedTargets.Length - 1
            Dim target As BloodGlucoseTargetRecord = record.Bolus.BloodGlucoseTarget(index)
            Assert.True(condition:=target.IsValid)
            Assert.Equal(expected:=expectedTargets(index).Time,
                         actual:=target.Time)
            Assert.Equal(expected:=expectedTargets(index).Low,
                         actual:=target.Low)
            Assert.Equal(expected:=expectedTargets(index).High,
                         actual:=target.High)
        Next
    End Sub

    <Fact>
    Public Sub LegacyReportAssociatesReorderedPatternsWithTheirSchedules()
        Dim record As PdfSettingsRecord =
            LoadFixture(fileName:="Test03.pdf",
                        modelNumber:="MMT-1812")

        Dim active As NamedBasalRecord =
            record.Basal.NamedBasal(key:="Basal 2")

        Dim inactive As NamedBasalRecord =
            record.Basal.NamedBasal(key:="Basal 1")

        Assert.True(condition:=record.IsValid)
        Assert.True(condition:=active.IsValid)
        Assert.True(condition:=active.Active)
        Assert.Equal(expected:="0,775 U",
                     actual:=active.Total24Hour)
        Assert.NotEmpty(collection:=active.BasalRates)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=active.BasalRates(index:=0).Time)
        Assert.Equal(expected:=0.025F,
                     actual:=active.BasalRates(index:=0).UnitsPerHr)
        Assert.True(condition:=inactive.IsValid)
        Assert.False(condition:=inactive.Active)
        Assert.Equal(expected:="2,550 U",
                     actual:=inactive.Total24Hour)
        Assert.NotEmpty(collection:=inactive.BasalRates)
        Assert.Equal(expected:=0.1F,
                     actual:=inactive.BasalRates(index:=0).UnitsPerHr)
        Assert.Equal(expected:=0.075F,
                     actual:=inactive.BasalRates(index:=1).UnitsPerHr)

        Dim expectedActive As (Time As TimeOnly, Rate As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 0.025F), (New TimeOnly(hour:=1, minute:=0), 0.025F),
            (New TimeOnly(hour:=2, minute:=0), 0.025F), (New TimeOnly(hour:=3, minute:=0), 0.025F),
            (New TimeOnly(hour:=4, minute:=0), 0.025F), (New TimeOnly(hour:=5, minute:=0), 0.025F),
            (New TimeOnly(hour:=6, minute:=0), 0.025F), (New TimeOnly(hour:=17, minute:=0), 0.05F),
            (New TimeOnly(hour:=23, minute:=0), 0.05F)}
        Dim expectedInactiveRates As Single() = {
            0.1F, 0.075F, 0.075F, 0.075F, 0.075F, 0.075F, 0.075F, 0.1F,
            0.15F, 0.15F, 0.1F, 0.1F, 0.075F, 0.075F, 0.075F, 0.075F,
            0.1F, 0.1F, 0.15F, 0.2F, 0.2F, 0.15F, 0.1F, 0.1F}
        Assert.Equal(expected:=expectedActive.Length,
                     actual:=active.BasalRates.Count)
        For index As Integer = 0 To expectedActive.Length - 1
            Assert.True(condition:=active.BasalRates(index).IsValid)
            Assert.Equal(expected:=expectedActive(index).Time,
                         actual:=active.BasalRates(index).Time)
            Assert.Equal(expected:=expectedActive(index).Rate,
                         actual:=active.BasalRates(index).UnitsPerHr)
        Next
        Assert.Equal(expected:=expectedInactiveRates.Length,
                     actual:=inactive.BasalRates.Count)
        For index As Integer = 0 To expectedInactiveRates.Length - 1
            Assert.True(condition:=inactive.BasalRates(index).IsValid)
            Assert.Equal(expected:=New TimeOnly(hour:=index, minute:=0),
                         actual:=inactive.BasalRates(index).Time)
            Assert.Equal(expected:=expectedInactiveRates(index),
                         actual:=inactive.BasalRates(index).UnitsPerHr)
        Next

        Dim predicate As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active
            End Function
        Assert.Single(collection:=record.Basal.NamedBasal.Values.Where(predicate))
    End Sub

    <Fact>
    Public Sub LegacyReportPreservesAllBolusScheduleRows()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test07.pdf",
                                                      modelNumber:="MMT-1886")
        Dim expectedRatios As (Time As TimeOnly, Value As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 9.6F), (New TimeOnly(hour:=6, minute:=0), 8.7F),
            (New TimeOnly(hour:=12, minute:=0), 8.8F), (New TimeOnly(hour:=19, minute:=0), 8.8F)}
        Dim expectedSensitivity As (Time As TimeOnly, Value As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 75.0F), (New TimeOnly(hour:=13, minute:=0), 80.0F),
            (New TimeOnly(hour:=16, minute:=0), 75.0F)}
        Dim expectedTargets As (Time As TimeOnly, Low As Single, High As Single)() = {
            (New TimeOnly(hour:=0, minute:=0), 100.0F, 130.0F),
            (New TimeOnly(hour:=5, minute:=30), 100.0F, 130.0F),
            (New TimeOnly(hour:=22, minute:=0), 100.0F, 140.0F)}

        Assert.Equal(expected:=expectedRatios.Length,
                     actual:=record.Bolus.DeviceCarbohydrateRatios.Count)
        For index As Integer = 0 To expectedRatios.Length - 1
            Dim actual As DeviceCarbRatioRecord = record.Bolus.DeviceCarbohydrateRatios(index)
            Assert.True(condition:=actual.IsValid)
            Assert.Equal(expected:=expectedRatios(index).Time,
                         actual:=actual.Time)
            Assert.Equal(expected:=expectedRatios(index).Value,
                         actual:=actual.Ratio)
        Next
        Assert.Equal(expected:=expectedSensitivity.Length,
                     actual:=record.Bolus.InsulinSensitivity.Count)
        For index As Integer = 0 To expectedSensitivity.Length - 1
            Dim actual As InsulinSensitivityRecord = record.Bolus.InsulinSensitivity(index)
            Assert.True(condition:=actual.IsValid)
            Assert.Equal(expected:=expectedSensitivity(index).Time,
                         actual:=actual.Time)
            Assert.Equal(expected:=expectedSensitivity(index).Value,
                         actual:=actual.Sensitivity)
        Next
        Assert.Equal(expected:=expectedTargets.Length,
                     actual:=record.Bolus.BloodGlucoseTarget.Count)
        For index As Integer = 0 To expectedTargets.Length - 1
            Dim actual As BloodGlucoseTargetRecord = record.Bolus.BloodGlucoseTarget(index)
            Assert.True(condition:=actual.IsValid)
            Assert.Equal(expected:=expectedTargets(index).Time,
                         actual:=actual.Time)
            Assert.Equal(expected:=expectedTargets(index).Low,
                         actual:=actual.Low)
            Assert.Equal(expected:=expectedTargets(index).High,
                         actual:=actual.High)
        Next
    End Sub

    <Fact>
    Public Sub LegacyReportPreservesMultipleHighAlerts()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test09.pdf",
                                                      modelNumber:="MMT-1884")
        Dim alerts As List(Of HighAlertRecord) = record.HighAlerts.HighAlert

        Assert.Equal(expected:=3,
                     actual:=alerts.Count)

        Dim expected As (Start As String, Limit As String)() = {
            ("0:00", "165"),
            ("2:00", "200"),
            ("14:00", "165")}

        For index As Integer = 0 To expected.Length - 1
            Assert.True(condition:=alerts(index).IsValid)
            Const separator As Char = ":"c
            Assert.Equal(expected:=New TimeOnly(hour:=Integer.Parse(s:=expected(index).Start.Split(separator)(0)),
                                                minute:=Integer.Parse(s:=expected(index).Start.Split(separator)(1))),
                         actual:=alerts(index).Start)
            Assert.Equal(expected:=expected(index).Limit,
                         actual:=alerts(index).HighLimit)
            Assert.Equal(expected:="True",
                         actual:=alerts(index).AlertBeforeHigh)
            Assert.Equal(expected:="False",
                         actual:=alerts(index).AlertOnHigh)
            Assert.Equal(expected:="True",
                         actual:=alerts(index).RiseAlert)
            Assert.Equal(expected:="^^",
                         actual:=alerts(index).RaiseLimit)
            Assert.Equal(expected:="On",
                         actual:=alerts(index).SnoozeOn)
            Assert.Equal(expected:=TimeSpan.Parse(s:="01:00:00"),
                         actual:=alerts(index).SnoozeTime)
        Next
        Assert.Equal(expected:=New TimeOnly(hour:=2, minute:=0),
                     actual:=alerts(index:=0).End)
        Assert.Equal(expected:=New TimeOnly(hour:=14, minute:=0),
                     actual:=alerts(index:=1).End)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=alerts(index:=2).End)
    End Sub

    <Fact>
    Public Sub LegacyReportPreservesMultipleLowAlerts()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test07.pdf",
                                                      modelNumber:="MMT-1886")
        Dim alerts As List(Of LowAlertRecord) = record.LowAlerts.LowAlert

        Assert.Equal(expected:=2,
                     actual:=alerts.Count)
        Assert.True(condition:=alerts(index:=0).IsValid)
        Assert.Equal(expected:="0:00".ToTimeOnly(),
                     actual:=alerts(index:=0).Start)
        Assert.Equal(expected:="70",
                     actual:=alerts(index:=0).LowLimit)
        Assert.Equal(expected:="Before Low",
                     actual:=alerts(index:=0).Suspend)
        Assert.Equal(expected:="True",
                     actual:=alerts(index:=0).AlertOnLow)
        Assert.True(condition:=alerts(index:=1).IsValid)
        Assert.Equal(expected:=New TimeOnly(hour:=7, minute:=0),
                     actual:=alerts(index:=1).Start)
        Assert.Equal(expected:="65",
                     actual:=alerts(index:=1).LowLimit)
        Assert.Equal(expected:="Before Low",
                     actual:=alerts(index:=1).Suspend)
        Assert.Equal(expected:="True",
                     actual:=alerts(index:=1).AlertOnLow)
    End Sub

    <Fact>
    Public Sub LegacyReportPreservesSettings()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test01.pdf",
                                                      modelNumber:="MMT-1884")

        Assert.True(condition:=record.IsValid)
        Assert.False(condition:=record.IsFlex)
        Assert.Equal(expected:=4.0F,
                     actual:=record.Basal.MaximumBasalRate)
        Dim basal As NamedBasalRecord = record.Basal.NamedBasal(key:="Basal 1")
        Assert.True(condition:=basal.IsValid)
        Assert.True(condition:=basal.Active)
        Assert.Equal(expected:="36.300 U",
                     actual:=basal.Total24Hour)

        Dim predicate As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord) As Boolean
                Return pattern.Active
            End Function
        Assert.Single(collection:=record.Basal.NamedBasal.Values.Where(predicate))
        Dim rates As List(Of BasalRateRecord) = basal.BasalRates
        Assert.Equal(expected:=4,
                     actual:=rates.Count)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=rates(index:=0).Time)
        Assert.Equal(expected:=1.3F,
                     actual:=rates(index:=0).UnitsPerHr)
        Assert.Equal(expected:=New TimeOnly(hour:=3, minute:=0),
                     actual:=rates(index:=1).Time)
        Assert.Equal(expected:=1.5F,
                     actual:=rates(index:=1).UnitsPerHr)
        Assert.Equal(expected:=New TimeOnly(hour:=12, minute:=30),
                     actual:=rates(index:=2).Time)
        Assert.Equal(expected:=1.7F,
                     actual:=rates(index:=2).UnitsPerHr)
        Assert.Equal(expected:=New TimeOnly(hour:=17, minute:=0),
                     actual:=rates(index:=3).Time)
        Assert.Equal(expected:=1.5F,
                     actual:=rates(index:=3).UnitsPerHr)
        Assert.Equal(expected:="On",
                     actual:=record.Bolus.BolusWizard.BolusWizard)
        Assert.Equal(expected:=2.0F,
                     actual:=record.Bolus.BolusWizard.ActiveInsulinTime)
        Assert.Equal(expected:=25.0F,
                     actual:=record.Bolus.BolusWizard.MaximumBolus)
        Assert.Equal(expected:="mg/dL",
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
        Assert.Equal(expected:=0.025F,
                     actual:=record.Bolus.EasyBolus.BolusIncrement)
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.Equal(expected:=New TimeOnly(hour:=0, minute:=0),
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Time)
        Assert.Equal(expected:=4.5F,
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Ratio)
        Assert.Single(collection:=record.Bolus.InsulinSensitivity)
        Assert.Equal(expected:=25.0F,
                     actual:=record.Bolus.InsulinSensitivity(index:=0).Sensitivity)
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
        Assert.Equal(expected:=90.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).Low)
        Assert.Equal(expected:=110.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).High)
        Assert.Equal(expected:="On",
                     actual:=record.SmartGuard.SmartGuard)
        Assert.Equal(expected:=100.0F,
                     actual:=record.SmartGuard.Target)
        Assert.Equal(expected:="On",
                     actual:=record.SmartGuard.AutoCorrection)
        Assert.Equal(expected:="15 U",
                     actual:=record.Reminders.Amount)
        Assert.Equal(expected:="On",
                     actual:=record.Sensor.SensorOn)
    End Sub

    <Theory>
    <InlineData("Test01.pdf", "MMT-1884")>
    <InlineData("Test04.pdf", "MMT-1884")>
    <InlineData("Test05.pdf", "MMT-1885")>
    <InlineData("Test06.pdf", "MMT-1886")>
    <InlineData("Test08.pdf", "MMT-1884")>
    <InlineData("Test09.pdf", "MMT-1884")>
    <InlineData("Test10.pdf", "MMT-1886")>
    Public Sub LegacySingleRowBolusSchedulesHaveNoExtraRows(fileName As String, modelNumber As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber)
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.Single(collection:=record.Bolus.InsulinSensitivity)
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
    End Sub

End Class
