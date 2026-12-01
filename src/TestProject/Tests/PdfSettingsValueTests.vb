' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports Xunit

<Collection("Sequential")>
Public Class PdfSettingsValueTests

    Private Shared Function LoadFixture(fileName As String, modelNumber As String) As PdfSettingsRecord
        Dim path As String = IO.Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath:=path)
        Using patient As New TestPatientScope(modelNumber)
            Dim record As New PdfSettingsRecord(pdfFilePath:=path)
            Assert.True(condition:=record.IsValid, userMessage:=$"Failed to parse PDF fixture {fileName}.")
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
            Assert.All(collection:=rates, action:=Sub(rate As BasalRateRecord) Assert.True(condition:=rate.IsValid))
        Finally
            CurrentPdf = previous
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
        Dim record As PdfSettingsRecord = LoadFixture(fileName, expectedDeviceModel)

        Assert.Equal(expected:=expectedUserName,
                     actual:=record.UserName)
        Assert.Equal(expected:=expectedDeviceFamily,
                     actual:=record.DeviceFamily)
        Assert.Equal(expected:=expectedDeviceModel,
                     actual:=record.DeviceModel)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesCarbohydrateRatio(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber:="MMT-8162")
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.Equal(expected:=5.0F,
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Ratio)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesGlucoseUnits(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber:="MMT-8162")
        Assert.Equal(expected:="mg/dL",
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesSettings(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber:="MMT-8162")

        Assert.True(condition:=record.IsValid)
        Assert.True(condition:=record.IsFlex)
        Assert.Equal(expected:=2.0F,
                     actual:=record.Basal.MaximumBasalRate)
        Dim normal As NamedBasalRecord = record.Basal.NamedBasal(key:="Normal")
        Assert.True(condition:=normal.IsValid)
        Assert.True(condition:=normal.Active)
        Assert.Single(collection:=record.Basal.NamedBasal.Values.Where(
            predicate:=Function(pattern As NamedBasalRecord)
                           Return pattern.Active
                       End Function))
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
        Assert.Equal(expected:="3 days",
                     actual:=record.Reminders.SetChange.TimeLeft)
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
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReportPreservesSmartGuardTarget(fileName As String)
        Dim record As PdfSettingsRecord = LoadFixture(fileName, modelNumber:="MMT-8162")
        Assert.Equal(expected:=90.0F,
                     actual:=record.SmartGuard.Target)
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

    <Fact>
    Public Sub LegacyReportAssociatesReorderedPatternsWithTheirSchedules()
        Dim record As PdfSettingsRecord =
            LoadFixture(fileName:="Test03.pdf", modelNumber:="MMT-1812")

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

        Dim predicate As Func(Of NamedBasalRecord, Boolean) =
            Function(pattern As NamedBasalRecord)
                Return pattern.Active
            End Function
        Assert.Single(collection:=record.Basal.NamedBasal.Values.Where(predicate))
    End Sub

    <Fact>
    Public Sub LegacyReportPreservesSettings()
        Dim record As PdfSettingsRecord = LoadFixture(fileName:="Test01.pdf", modelNumber:="MMT-1884")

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

End Class
