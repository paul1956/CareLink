' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class ParserSectionTests

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexAlertsPreserveReportedSchedules(fileName As String)
        Dim path As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath:=path)
        Dim text As String = ExtractPdfPigLayoutText(filePath:=path, startPageNumber:=0, endPageNumber:=1)
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines:=text.SplitLines(Trim:=True), record)

        parser.ParseAlertsAndUtilities()

        record.LowAlerts.LowAlert.Should().HaveCount(expected:=2)
        record.HighAlerts.HighAlert.Should().HaveCount(expected:=2)
        record.LowAlerts.LowAlert(index:=0).Start.HasValue.Should().BeTrue()
        record.LowAlerts.LowAlert(index:=0).Start.Value.Should().Be(expected:=TimeOnly.MinValue)
        record.LowAlerts.LowAlert(index:=1).Start.HasValue.Should().BeFalse()
        record.HighAlerts.HighAlert(index:=0).Start.HasValue.Should().BeTrue()
        record.HighAlerts.HighAlert(index:=0).Start.Value.Should().Be(expected:=TimeOnly.MinValue)
        record.HighAlerts.HighAlert(index:=1).Start.HasValue.Should().BeFalse()
        record.HighAlerts.HighAlert(index:=0).SnoozeTime.Should().Be(expected:=TimeSpan.FromHours(value:=2))
        record.HighAlerts.HighAlert(index:=1).SnoozeTime.HasValue.Should().BeFalse()
        For Each alert As LowAlertRecord In record.LowAlerts.LowAlert
            alert.End.HasValue.Should().BeFalse()
        Next
        For Each alert As HighAlertRecord In record.HighAlerts.HighAlert
            alert.End.HasValue.Should().BeFalse()
        Next

        Dim previous As PdfSettingsRecord = CurrentPdf
        Try
            record.IsFlex = True
            CurrentPdf = record
            Dim times As TimeOnly() = {New TimeOnly(hour:=0, minute:=0),
                                       New TimeOnly(hour:=12, minute:=0),
                                       New TimeOnly(hour:=23, minute:=59)}
            For Each triggerTime As TimeOnly In times
                LowAlertsRecord.GetLowAlertRecord(triggerTime).Should().BeSameAs(
                    expected:=record.LowAlerts.LowAlert(index:=0))
            Next
        Finally
            CurrentPdf = previous
        End Try
    End Sub

    <Fact>
    Public Sub FlexBasalNamesPreservePunctuationAndUnicode()
        Dim lines As New List(Of String) From {
            "Été / 7-day (active) (U/Hr) 12:00 AM - 12:00 AM 0.8  Weekend (A+B) (U/Hr) 12:00 AM - 12:00 AM 1.0"}
        Dim patterns As Dictionary(Of String, NamedBasalRecord) = ParseNamedBasals(lines)
        Assert.Equal(expected:=2,
                     actual:=patterns.Count)
        Assert.True(condition:=patterns(key:="Été / 7-day").Active)
        Assert.True(condition:=patterns(key:="Été / 7-day").IsValid)
        Assert.False(condition:=patterns(key:="Weekend (A+B)").Active)
        Assert.True(condition:=patterns(key:="Weekend (A+B)").IsValid)
    End Sub

    <Fact>
    Public Sub FlexBasalNamesRejectDuplicates()
        Dim lines As New List(Of String) From {
            "Custom (active) (U/Hr) 12:00 AM - 12:00 AM 0.8",
            "Custom (U/Hr) 12:00 AM - 12:00 AM 1.0"}
        Dim testCode As Action =
            Sub()
                ParseNamedBasals(lines)
            End Sub
        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

    <Theory>
    <InlineData("12:00 AM", "08:00 AM", "08:00 PM", "12:00 AM")>
    <InlineData("12:00am", "8:00am", "8:00pm", "12:00am")>
    <InlineData("00:00", "08:00", "20:00", "24:00")>
    <InlineData("0:00", "8:00", "20:00", "0:00")>
    <InlineData("00:00", "08:00 AM", "20:00", "12:00 AM")>
    Public Sub FlexBasalParsesBothTimeFormats(midnight As String, morning As String, evening As String,
                                              endOfDay As String)
        For Each split As Boolean In {False, True}
            Dim lines As New List(Of String)()
            If split Then
                lines.Add(item:="Normal (active) (U/h)  24h total 23.2 U")
                lines.Add(item:=$"{midnight} - {morning}  0.8")
            Else
                lines.Add(item:=$"Normal (active) (U/Hr) {midnight} - {morning} 0.8")
            End If
            lines.Add(item:=$"{morning} - {evening}  1.0")
            lines.Add(item:=$"{evening} - {endOfDay}  1.2")

            Dim patterns As Dictionary(Of String, NamedBasalRecord) = ParseNamedBasals(lines)
            patterns.Should().ContainKey(expected:="Normal")
            Dim normal As NamedBasalRecord = patterns(key:="Normal")
            normal.IsValid.Should().BeTrue()
            normal.BasalRates.Should().HaveCount(expected:=3)
            normal.BasalRates(index:=0).Time.Should().Be(expected:=TimeOnly.MinValue)
            normal.BasalRates(index:=1).Time.Should().Be(expected:=New TimeOnly(hour:=8, minute:=0))
            normal.BasalRates(index:=2).Time.Should().Be(expected:=New TimeOnly(hour:=20, minute:=0))
            normal.Total24Hour.Should().Be(expected:="23.2")
        Next
    End Sub

    <Fact>
    Public Sub FlexBasalParsesScheduleFollowingItsHeading()
        Dim lines As New List(Of String) From {
            "Normal (active) (U/h)  24h total 22.4 U",
            "12:00 AM - 8:00 AM  0.8",
            "8:00 AM - 12:00 AM  1.0"}
        Dim patterns As Dictionary(Of String, NamedBasalRecord) = ParseNamedBasals(lines)
        patterns.Should().ContainKey(expected:="Normal")
        Dim normal As NamedBasalRecord = patterns(key:="Normal")
        normal.Active.Should().BeTrue()
        normal.IsValid.Should().BeTrue()
        normal.BasalRates.Should().HaveCount(expected:=2)
        normal.BasalRates(index:=0).UnitsPerHr.Should().BeApproximately(expectedValue:=0.8F,
                                                                        precision:=0.001F)
        normal.BasalRates(index:=1).Time.Should().Be(expected:=New TimeOnly(hour:=8, minute:=0))
        normal.BasalRates(index:=1).UnitsPerHr.Should().BeApproximately(expectedValue:=1.0F,
                                                                        precision:=0.001F)
        normal.Total24Hour.Should().Be(expected:="22.4")
    End Sub

    <Theory>
    <InlineData("12:00 AM - 8:00 AM 0.8", "")>
    <InlineData("12:00 AM - 8:00 AM 0.8", "9:00 AM - 12:00 AM 1.0")>
    <InlineData("00:00 - 25:00 0.8", "")>
    Public Sub FlexBasalRejectsIncompleteSplitSchedules(first As String, second As String)
        Dim lines As New List(Of String) From {
            "Normal (active) (U/h)  24h total 22.4 U", first}
        If second.Length > 0 Then lines.Add(item:=second)
        Dim parse As Action =
            Sub()
                ParseNamedBasals(lines)
            End Sub
        parse.Should().Throw(Of InvalidDataException)()
    End Sub

    <Fact>
    Public Sub FlexBasalRejectsUnrecognizedSplitScheduleRows()
        Dim lines As New List(Of String) From {
            "Normal (active) (U/h)  24h total 19.2 U",
            "12:00 AM - 12:00 AM  0.8",
            "unrecognized continuation"}
        Dim parse As Action =
            Sub()
                ParseNamedBasals(lines)
            End Sub
        parse.Should().Throw(Of InvalidDataException)()
    End Sub

    <Fact>
    Public Sub FlexBasalRetainsUnavailableNamedPattern()
        Dim lines As New List(Of String) From {
            "Day (active) (U/Hr) 12:00 AM - 12:00 AM 0.8  Travel-plan (U/Hr) --"}
        Dim patterns As Dictionary(Of String, NamedBasalRecord) = ParseNamedBasals(lines)
        Assert.Equal(expected:=2,
                     actual:=patterns.Count)
        Assert.True(condition:=patterns(key:="Day").IsValid)
        Assert.False(condition:=patterns(key:="Travel-plan").IsValid)
        Assert.Empty(collection:=patterns(key:="Travel-plan").BasalRates)
    End Sub

    <Fact>
    Public Sub FlexLowAlertLookupDoesNotInventMissingDaySchedule()
        Dim previous As PdfSettingsRecord = CurrentPdf
        Try
            CurrentPdf = New PdfSettingsRecord With {.IsFlex = True}
            CurrentPdf.LowAlerts.LowAlert.Add(item:=New LowAlertRecord With {.Name = "Day"})
            CurrentPdf.LowAlerts.LowAlert.Add(item:=New LowAlertRecord With {
                .Name = "Night",
                .Start = New TimeOnly(hour:=23, minute:=0)})

            Dim triggerTime As New TimeOnly(hour:=0, minute:=0)
            LowAlertsRecord.GetLowAlertRecord(triggerTime).Should().BeNull()
        Finally
            CurrentPdf = previous
        End Try
    End Sub

    <Theory>
    <InlineData(0, 0, "Night")>
    <InlineData(6, 59, "Night")>
    <InlineData(7, 0, "Day")>
    <InlineData(22, 59, "Day")>
    <InlineData(23, 0, "Night")>
    <InlineData(23, 59, "Night")>
    Public Sub FlexLowAlertLookupUsesDayAndNightStartBoundaries(hour As Integer, minute As Integer, expected As String)
        Dim previous As PdfSettingsRecord = CurrentPdf
        Try
            CurrentPdf = New PdfSettingsRecord With {.IsFlex = True}
            CurrentPdf.LowAlerts.LowAlert.Add(item:=New LowAlertRecord With {
                .Name = "Day",
                .Start = New TimeOnly(hour:=7, minute:=0)})
            CurrentPdf.LowAlerts.LowAlert.Add(item:=New LowAlertRecord With {
                .Name = "Night",
                .Start = New TimeOnly(hour:=23, minute:=0)})

            Dim triggerTime As New TimeOnly(hour, minute)
            Dim alert As LowAlertRecord =
                LowAlertsRecord.GetLowAlertRecord(triggerTime)

            alert.Should().NotBeNull()
            alert.Name.Should().Be(expected)
        Finally
            CurrentPdf = previous
        End Try
    End Sub

    <Fact>
    Public Sub FlexOptionalDeviceInfoLeavesMissingSectionsUnset()
        Dim lines As New List(Of String) From {
            "Data source  MiniMed Flex (MMT-8162)",
            "Basal pattern settings",
            "Therapy time  Not in app settings"}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(lines, record)

        parser.ParseOptionalDeviceInfo()

        record.About.Model.Should().BeNull()
        record.AppSettings.TherapyTime.Should().BeNull()
    End Sub

    <Fact>
    Public Sub FlexOptionalDeviceInfoLeavesMissingValuesUnset()
        Dim lines As New List(Of String) From {
            "App settings",
            "About",
            "MMT-8162  MiniMed Flex 2",
            "Therapy time  Outside app settings"}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(lines, record)

        parser.ParseOptionalDeviceInfo()

        record.AppSettings.TherapyTime.Should().BeNull()
        record.About.Model.ModelNumber.Should().Be(expected:="MMT-8162")
        record.About.Model.ModelName.Should().Be(expected:="MiniMed Flex 2")
        record.About.Model.SerialNumber.Should().BeNull()
    End Sub

    <Fact>
    Public Sub FlexOptionalDeviceInfoParsesInterleavedSections()
        Dim lines As New List(Of String) From {
            "Glucose settings - highs  Day  Night  App settings",
            "Starts at  0:00  N/A  Therapy time  Example Standard",
            "High limit  180  N/A  About",
            "Rise alert  Off  Off",
            "Alert on high  On  On  MMT-8162  MiniMed Flex 2  AB12345678"}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(lines, record)

        parser.ParseOptionalDeviceInfo()

        record.AppSettings.TherapyTime.Should().Be(expected:="Example Standard")
        record.About.Model.Should().NotBeNull()
        record.About.Model.ModelNumber.Should().Be(expected:="MMT-8162")
        record.About.Model.ModelName.Should().Be(expected:="MiniMed Flex 2")
        record.About.Model.SerialNumber.Should().Be(expected:="AB12345678")
    End Sub

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub FlexReminderDurationsMatchReport(fileName As String)
        Dim path As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath:=path)
        Dim text As String = ExtractPdfPigLayoutText(filePath:=path,
                                                     startPageNumber:=0,
                                                     endPageNumber:=1)
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines:=text.SplitLines(Trim:=True), record)

        parser.ParseSmartGuardAndReminders()

        record.Reminders.LowPumpBattery.IsLessThan.Should().BeTrue()
        record.Reminders.LowPumpBattery.Duration.Should().Be(expected:=TimeSpan.FromHours(value:=10))
        record.Reminders.SetChange.Duration.Should().Be(expected:=TimeSpan.FromDays(value:=3))
    End Sub

    <Fact>
    Public Sub LowAlertLookupSkipsUnavailableStarts()
        Dim previous As PdfSettingsRecord = CurrentPdf
        Try
            CurrentPdf = New PdfSettingsRecord()
            CurrentPdf.LowAlerts.LowAlert.Add(item:=New LowAlertRecord())

            Dim triggerTime As New TimeOnly(hour:=3, minute:=0)
            LowAlertsRecord.GetLowAlertRecord(triggerTime).Should().BeNull()

            Dim active As New LowAlertRecord With {
                .Start = New TimeOnly(hour:=2, minute:=0),
                .End = New TimeOnly(hour:=4, minute:=0)}
            CurrentPdf.LowAlerts.LowAlert.Add(item:=active)
            LowAlertsRecord.GetLowAlertRecord(triggerTime).Should().BeSameAs(expected:=active)
        Finally
            CurrentPdf = previous
        End Try
    End Sub

    <Fact>
    Public Sub ParseAlertsAndUtilities_PopulatesAlertsAndUtilities()
        Dim allLines As New List(Of String) From {
            "Glucose settings - lows  Day  Night",
            "Header2  07:00  23:00",
            "Header3  3  4",
            "Header4  1  2",
            "Header5  On  Off",
            "Header6  Before  After",
            "Header7  10  20",
            "Header8  5  6",
            "Header9  2  3",
            "Header10  1  2",
            "Header11  On  Off",
            "Glucose settings - highs  Day  Night",
            "H2  07:00  23:00",
            "H3  8  9",
            "H4  Rise1  Rise2",
            "H5  On  Off",
            "H6  Before  After",
            "H7  30",
            "H8  5  6",
            "Alert volume and mute",
            "Pump sound  On",
            "Pump vibration  Off",
            "Lost communication  On"
        }
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)
        parser.ParseAlertsAndUtilities()
        Assert.Equal(expected:=2,
                     actual:=record.LowAlerts.LowAlert.Count)
        Assert.Equal(expected:="Day",
                     actual:=record.LowAlerts.LowAlert(index:=0).Name)
        Assert.Equal(expected:="3",
                     actual:=record.LowAlerts.LowAlert(index:=0).LowLimit)
        Assert.Equal(expected:="Night",
                     actual:=record.LowAlerts.LowAlert(index:=1).Name)
        Assert.Equal(expected:="4",
                     actual:=record.LowAlerts.LowAlert(index:=1).LowLimit)
        Assert.Equal(expected:=2,
                     actual:=record.HighAlerts.HighAlert.Count)
        Assert.Equal(expected:="Day",
                     actual:=record.HighAlerts.HighAlert(index:=0).Name)
        Assert.Equal(expected:="8",
                     actual:=record.HighAlerts.HighAlert(index:=0).HighLimit)
        Assert.Equal(expected:="9",
                     actual:=record.HighAlerts.HighAlert(index:=1).HighLimit)
        Assert.Equal(expected:="On",
                     actual:=record.Utilities.PumpSounds)
        Assert.Equal(expected:="Off",
                     actual:=record.Utilities.PumpVibrations)
        Assert.Equal(expected:="On",
                     actual:=record.Utilities.LostCommunication)
    End Sub

    <Fact>
    Public Sub ParseBasal_NoBasalPatterns()
        Dim allLines As New List(Of String) From {
            "Max Basal Rate  2.5 U/Hr",
            "Basal pattern settings"}
        Dim record As New PdfSettingsRecord()
        record.Basal.NamedBasal.Add(key:="Stale", value:=New NamedBasalRecord())
        Dim parser As New PdfSectionParser(allLines, record)
        parser.ParseBasal()
        record.Basal.MaximumBasalRate.Should().BeApproximately(expectedValue:=2.5F,
                                                               precision:=0.01F)
        record.Basal.NamedBasal.Should().BeEmpty()
    End Sub

    <Fact>
    Public Sub ParseBasal_SetsMaximumBasal()
        Dim allLines As New List(Of String) From {
            "Max Basal Rate  2.5 U/Hr",
            "Basal pattern settings",
            "normal (active) (U/Hr)  12:00 AM - 12:00 AM  0.8  sick (U/Hr)  12:00 AM - 8:00 AM 1.4",
            "                                                               8:00 AM - 12:00 AM 1.6",
            "basal 2 (U/Hr)  12:00 AM - 12:00 AM  0.9 "}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)
        parser.ParseBasal()
        record.Basal.NamedBasal.Should().NotBeEmpty()
        record.Basal.NamedBasal(key:="normal").IsValid.Should().BeTrue()
        record.Basal.NamedBasal(key:="sick").IsValid.Should().BeTrue()
        record.Basal.NamedBasal(key:="basal 2").IsValid.Should().BeTrue()
        record.Basal.MaximumBasalRate.Should().BeApproximately(expectedValue:=2.5F,
                                                               precision:=0.01F)
        Dim normal As NamedBasalRecord = record.Basal.NamedBasal(key:="normal")
        Assert.True(condition:=normal.Active)
        Assert.Single(collection:=normal.BasalRates)
        Assert.Equal(expected:=0.8F,
                     actual:=normal.BasalRates(index:=0).UnitsPerHr)
        Dim sick As NamedBasalRecord = record.Basal.NamedBasal(key:="sick")
        Assert.False(condition:=sick.Active)
        Assert.Equal(expected:=2,
                     actual:=sick.BasalRates.Count)
        Assert.Equal(expected:=New TimeOnly(hour:=8, minute:=0),
                     actual:=sick.BasalRates(index:=1).Time)
        Assert.Equal(expected:=1.6F,
                     actual:=sick.BasalRates(index:=1).UnitsPerHr)
    End Sub

    <Theory>
    <InlineData("mg/dL", "mg/dL")>
    <InlineData("mmol/L", "mmol/L")>
    Public Sub ParseBolus_IdentifiesGlucoseUnits(reportUnit As String, expectedUnit As String)
        Dim allLines As New List(Of String) From {
            "Active insulin time  3 h",
            "Max bolus  8 U",
            $"Glucose units  {reportUnit}"}
        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-8162")
            Dim parser As New PdfSectionParser(allLines, record)
            parser.ParseBolus()
        End Using
        Assert.Equal(expected:=expectedUnit,
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
        Assert.Equal(expected:=3.0F,
                     actual:=record.Bolus.BolusWizard.ActiveInsulinTime)
        Assert.Equal(expected:=8.0F,
                     actual:=record.Bolus.BolusWizard.MaximumBolus)
    End Sub

    <Fact>
    Public Sub ParseBolus_PopulatesEasyBolusAndCarbRatio()
        Dim allLines As New List(Of String) From {
            "Active insulin time  2 h",
            "Max bolus  10 u",
            "Bolus increments  A  B  0.5 U",
            "10.0",
            "Carb ratio (g/U)",
            "25",
            "Insulin sensitivity",
            "90 - 110",
            "Blood Glucose Target Range"}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)
        Using patient As New TestPatientScope(modelNumber:="MMT-8162")
            parser.ParseBolus()
        End Using
        Assert.Equal(expected:=2.0F,
                     actual:=record.Bolus.BolusWizard.ActiveInsulinTime)
        Assert.Equal(expected:=10.0F,
                     actual:=record.Bolus.BolusWizard.MaximumBolus)
        Assert.Equal(expected:=0.5F,
                     actual:=record.Bolus.EasyBolus.BolusIncrement)
        Assert.Equal(expected:="mmol/L",
                     actual:=record.Bolus.BolusWizard.Units.BgUnits)
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.True(condition:=record.Bolus.DeviceCarbohydrateRatios(index:=0).IsValid)
        Assert.Equal(expected:=10.0F,
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Ratio)
        Assert.Single(collection:=record.Bolus.InsulinSensitivity)
        Assert.Equal(expected:=25.0F,
                     actual:=record.Bolus.InsulinSensitivity(index:=0).Sensitivity)
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
        Assert.True(condition:=record.Bolus.BloodGlucoseTarget(index:=0).IsValid)
        Assert.Equal(expected:=90.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).Low)
        Assert.Equal(expected:=110.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).High)
    End Sub

    <Fact>
    Public Sub ParseHighAlertsSkipsInterleavedUnrelatedRow()
        Dim allLines As New List(Of String) From {"Glucose settings - lows  Day  Night"}
        For index As Integer = 1 To 11
            allLines.Add(item:=If(index = 1, "Field  07:00  23:00", "Field  --  --"))
        Next

        Dim collection As IEnumerable(Of String) = {
            "Glucose settings - highs  Day  Night",
            "Start at  12:00 AM  8:00 PM",
            "High limit  180  200",
            "Other section  Off",
            "Rise alert  On  Off",
            "Alert on high  Off  On",
            "Alert before high  On  Off",
            "Max volume at night  N/A  On",
            "Snooze duration  30  60"}
        allLines.AddRange(collection)
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)
        parser.ParseAlertsAndUtilities()
        record.HighAlerts.HighAlert.Should().HaveCount(expected:=2)
        record.HighAlerts.HighAlert(index:=0).RiseAlert.Should().Be(expected:="On")
        record.HighAlerts.HighAlert(index:=0).AlertOnHigh.Should().Be(expected:="Off")
        record.HighAlerts.HighAlert(index:=0).AlertBeforeHigh.Should().Be(expected:="On")
        record.HighAlerts.HighAlert(index:=0).SnoozeTime.Should().Be(expected:=TimeSpan.FromMinutes(value:=30))
        record.HighAlerts.HighAlert(index:=1).SnoozeTime.Should().Be(expected:=TimeSpan.FromMinutes(value:=60))
    End Sub

    <Theory>
    <InlineData("On  <10 hr", True, 10)>
    <InlineData("On  2 hours", False, 2)>
    <InlineData("Off", False, 0)>
    Public Sub ParseReminders_PreservesBatteryThreshold(value As String, isLessThan As Boolean, hours As Integer)
        Dim allLines As New List(Of String) From {
            "SmartGuard settings",
            "SmartGuard  ON",
            "SmartGuard target  90 mg/dL",
            "Auto correct  ON",
            "Low reservoir  20",
            $"Low pump battery  {value}",
            "Low sensor life  Less than 24 hours",
            "Next line  More",
            "Set change  A  B  C  ON  3 days"}
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)

        parser.ParseSmartGuardAndReminders()

        record.Reminders.LowPumpBattery.IsLessThan.Should().Be(expected:=isLessThan)
        record.Reminders.LowPumpBattery.Duration.Should().Be(expected:=TimeSpan.FromHours(hours))
        record.Reminders.SetChange.Duration.Should().Be(expected:=TimeSpan.FromDays(value:=3))
    End Sub

    <Fact>
    Public Sub ParseSmartGuardAndReminders_PopulatesSmartGuardAndReminders()
        Dim allLines As New List(Of String) From {
            "SmartGuard™ settings",
            "SmartGuard™  --",
            "SmartGuard™ target  100 mg/dL",
            "Auto correct --",
            "User entered total daily dose  -- U",
            "Low reservoir  20",
            "Low pump battery  On  2 hours",
            "Low sensor life  Less than 24 hours  soon",
            "Next line  More"
        }
        Dim record As New PdfSettingsRecord()
        Dim parser As New PdfSectionParser(allLines, record)
        parser.ParseSmartGuardAndReminders()
        record.SmartGuard.Should().NotBeNull()
        record.SmartGuard.Target.Should().BeApproximately(expectedValue:=100.0F,
                                                          precision:=0.01F)
        record.Reminders.Should().NotBeNull()
        record.Reminders.LowPumpBattery.Should().NotBeNull()
        allLines = New List(Of String) From {
            "SmartGuard settings",
            "SmartGuard  ON",
            "SmartGuard target  90 mg/dL",
            "Auto correct ON",
            "User entered total daily dose  62 U 06-23-2026",
            "Low reservoir  20",
            "Low pump battery  On  2 hours",
            "Low sensor life  Less than 24 hours  soon",
            "Next line  More"
      }
        record = New PdfSettingsRecord()
        parser = New PdfSectionParser(allLines, record)
        parser.ParseSmartGuardAndReminders()
        Assert.Equal(expected:="ON",
                     actual:=record.SmartGuard.SmartGuard)
        record.SmartGuard.Target.Should().BeApproximately(expectedValue:=90.0F,
                                                          precision:=0.01F)
        Assert.Equal(expected:="20",
                     actual:=record.Reminders.Amount)
        Assert.Equal(expected:="On",
                     actual:=record.Reminders.LowPumpBattery.OnOff)
        Assert.Equal(expected:=TimeSpan.Parse(s:="02:00:00"),
                     actual:=record.Reminders.LowPumpBattery.Duration)
    End Sub

End Class
