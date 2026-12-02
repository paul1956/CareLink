' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports Xunit

<Collection("Sequential")>
Public Class ParserSmokeTests

    <Theory>
    <InlineData("Normal (U/Hr) 12:00 AM - 12:00 AM 0.8")>
    <InlineData("Normal (active) (U/Hr) 25:00 AM - 12:00 AM 0.8")>
    <InlineData("Normal (active) (U/Hr) --")>
    <InlineData("Normal (active) (U/Hr) --  Backup (U/Hr) 12:00 AM - 12:00 AM 0.8")>
    <InlineData("")>
    Public Sub ParseFlexRejectsMissingValidActiveBasal(pattern As String)
        Dim pageText As String = $"Example User  Header{vbLf}Basal pattern settings{vbLf}{pattern}{vbLf}"
        Dim record As New PdfSettingsRecord()
        Dim testCode As Action =
            Sub()
                ParseFlex(record, pageText)
            End Sub
        Assert.Throws(Of InvalidDataException)(testCode)
        Assert.False(condition:=record.IsValid)
    End Sub

    <Fact>
    Public Sub ParseFlex_SmokeTest()
        ' Minimal synthetic page text that includes the main sections the parser expects.
        Dim lines As New List(Of String) From {
            "Example User  Header",
            "Max Basal Rate  2.5 U/Hr",
            "Basal pattern settings",
            "normal (active) (U/Hr)  12:00 AM - 12:00 AM  0.8",
            "",
            "Active insulin time  2 h",
            "Max bolus  10 u",
            "Bolus increments  A  B  0.5 U",
            "12.5",
            "Carb ratio (g/U)",
            "2.0",
            "Insulin sensitivity",
            "4 - 6",
            "Blood Glucose Target Range",
            "SmartGuard™ settings",
            "SmartGuard™  On",
            "SmartGuard™ target  5.0 mmol/L",
            "Auto correct  On",
            "Low reservoir  20",
            "Low pump battery  On  2 hours",
            "Low sensor life  Less than 24 hours  soon",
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

        Dim pageText As String = String.Join(separator:=Environment.NewLine, values:=lines)

        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-8162")
            ParseFlex(record, pageText)
        End Using

        Assert.True(condition:=record.IsValid)
        Assert.Equal(expected:=2.5F,
                     actual:=record.Basal.MaximumBasalRate)
        Dim normal As NamedBasalRecord = record.Basal.NamedBasal(key:="normal")
        Assert.True(condition:=normal.IsValid)
        Assert.True(condition:=normal.Active)
        Assert.Single(collection:=normal.BasalRates)
        Assert.Equal(expected:=0.8F,
                     actual:=normal.BasalRates(index:=0).UnitsPerHr)
        Assert.Equal(expected:=0.5F,
                     actual:=record.Bolus.EasyBolus.BolusIncrement)
        Assert.Single(collection:=record.Bolus.DeviceCarbohydrateRatios)
        Assert.Equal(expected:=12.5F,
                     actual:=record.Bolus.DeviceCarbohydrateRatios(index:=0).Ratio)
        Assert.Single(collection:=record.Bolus.BloodGlucoseTarget)
        Assert.Equal(expected:=4.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).Low)
        Assert.Equal(expected:=6.0F,
                     actual:=record.Bolus.BloodGlucoseTarget(index:=0).High)
        Assert.Equal(expected:=5.0F,
                     actual:=record.SmartGuard.Target)
        Assert.Equal(expected:="20",
                     actual:=record.Reminders.Amount)
        Assert.Equal(expected:="3",
                     actual:=record.LowAlerts.LowAlert(index:=0).LowLimit)
        Assert.Equal(expected:="9",
                     actual:=record.HighAlerts.HighAlert(index:=1).HighLimit)
        Assert.Equal(expected:="On",
                     actual:=record.Utilities.PumpSounds)
    End Sub

End Class
