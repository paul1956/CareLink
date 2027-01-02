' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class TimeOnlyExtensionsTests

    <Fact>
    Public Sub FromTimeOnly_FormatsUnavailableValue()
        Dim value As TimeOnly? = Nothing

        value.FromTimeOnly(format:=Nothing).Should().Be(expected:="N/A")
    End Sub

    <Fact>
    Public Sub PdfAlertJsonAcceptsPreviousZeroSecondFormat()
        Const json As String = "{""Start"":""00:00:00"",""SnoozeTime"":""01:00:00""}"

        Dim alert As HighAlertRecord = json.FromJson(Of HighAlertRecord)()

        alert.Start.Should().Be(expected:=New TimeOnly(hour:=0, minute:=0))
        alert.SnoozeTime.Should().Be(expected:=TimeSpan.FromHours(value:=1))
    End Sub

    <Fact>
    Public Sub PdfAlertJsonPreservesUnavailableTimes()
        Dim alert As New HighAlertRecord()
        Dim json As String = alert.ToJson()
        Dim element As JsonElement = json.ParseJsonElement()

        element.GetProperty(propertyName:=NameOf(HighAlertRecord.Start)).ValueKind.Should().Be(
            expected:=JsonValueKind.Null)
        element.GetProperty(propertyName:=NameOf(HighAlertRecord.SnoozeTime)).ValueKind.Should().Be(
            expected:=JsonValueKind.Null)
        Dim restored As HighAlertRecord = json.FromJson(Of HighAlertRecord)()
        restored.Start.HasValue.Should().BeFalse()
        restored.SnoozeTime.HasValue.Should().BeFalse()
    End Sub

    <Fact>
    Public Sub PdfAlertTimesSerializeWithoutSecondsAndRoundTrip()
        Dim alert As New HighAlertRecord With {
            .Start = New TimeOnly(hour:=0, minute:=0),
            .End = New TimeOnly(hour:=14, minute:=5),
            .SnoozeTime = TimeSpan.FromMinutes(value:=90)}

        Dim json As String = alert.ToJson()
        Dim element As JsonElement = json.ParseJsonElement()
        element.GetProperty(propertyName:=NameOf(HighAlertRecord.Start)).GetString().Should().Be(expected:="0:00")
        element.GetProperty(propertyName:=NameOf(HighAlertRecord.End)).GetString().Should().Be(expected:="14:05")
        element.GetProperty(propertyName:=NameOf(HighAlertRecord.SnoozeTime)).GetString().Should().Be(expected:="1:30")
        Dim restored As HighAlertRecord = json.FromJson(Of HighAlertRecord)()
        restored.Start.Should().Be(expected:=alert.Start)
        restored.End.Should().Be(expected:=alert.End)
        restored.SnoozeTime.Should().Be(expected:=alert.SnoozeTime)
    End Sub

    <Fact>
    Public Sub PdfBacklightTimeoutRetainsSeconds()
        Dim utilities As New UtilitiesRecord With {.BackLightTimeout = TimeSpan.FromSeconds(value:=15)}
        Dim element As JsonElement = utilities.ToJson().ParseJsonElement()

        element.GetProperty(propertyName:=NameOf(UtilitiesRecord.BackLightTimeout)).GetString().Should().Be(
            expected:="00:00:15")
    End Sub

    <Fact>
    Public Sub PdfJsonRejectsSecondsInMinuteOnlyFields()
        Dim time As New BasalRateRecord With {.Time = New TimeOnly(hour:=12, minute:=30, second:=1)}
        Dim duration As New AlertRecord(onOff:="On", duration:=TimeSpan.FromSeconds(value:=15))
        Dim serializeTime As Action = Sub() JsonSerializer.Serialize(value:=time)
        Dim serializeDuration As Action = Sub() JsonSerializer.Serialize(value:=duration)

        serializeTime.Should().Throw(Of JsonException)()
        serializeDuration.Should().Throw(Of JsonException)()
    End Sub

    <Theory>
    <InlineData(0, "0:00")>
    <InlineData(4320, "3.00:00")>
    Public Sub PdfReminderDurationSerializesWithoutSecondsAndRoundTrips(minutes As Integer, expected As String)
        Dim alert As New AlertRecord(onOff:="On", duration:=TimeSpan.FromMinutes(value:=minutes))
        Dim json As String = alert.ToJson()
        Dim element As JsonElement = json.ParseJsonElement()

        element.GetProperty(propertyName:=NameOf(AlertRecord.Duration)).GetString().Should().Be(expected)
        Dim restored As AlertRecord = json.FromJson(Of AlertRecord)()
        restored.Duration.Should().Be(expected:=alert.Duration)
    End Sub

    <Theory>
    <InlineData("0:00", 0, 0)>
    <InlineData("07:05", 7, 5)>
    <InlineData("14:30", 14, 30)>
    <InlineData("23:59", 23, 59)>
    <InlineData("24:00", 0, 0)>
    <InlineData("12:00 AM", 0, 0)>
    <InlineData("2:30 PM", 14, 30)>
    <InlineData("02:30 PM", 14, 30)>
    <InlineData(" 02:30pm ", 14, 30)>
    <InlineData("08:05  am", 8, 5)>
    <InlineData("12:00 PM", 12, 0)>
    Public Sub ToTimeOnly_ParsesPdfTimes(value As String, hour As Integer, minute As Integer)
        Dim result As TimeOnly = value.ToTimeOnly()
        result.Should().Be(expected:=New TimeOnly(hour, minute))
    End Sub

    <Theory>
    <InlineData("25:00")>
    <InlineData("12:60")>
    <InlineData("N/A")>
    Public Sub ToTimeOnly_RejectsInvalidTimes(value As String)
        ArgumentNullException.ThrowIfNull(argument:=value)
        Dim convert As Action =
            Sub()
                value.ToTimeOnly()
            End Sub

        convert.Should().Throw(Of FormatException)()
    End Sub

End Class
