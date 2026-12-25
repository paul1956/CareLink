' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class TimeZoneExtensionsTests

    <Fact>
    Public Sub CalculateTimeZone_InvalidSavedId_DoesNotSilentlyUseAutomaticOrLocalTime()
        Dim mappings As New Dictionary(Of String, String)(Comparer) From {
            {"GMT Daylight Time", "invalid zone"}}

        CalculateTimeZone(timeZoneName:="GMT Daylight Time", mappings).Should().BeNull()
    End Sub

    <Theory>
    <InlineData("Israel Daylight Time", "Israel Standard Time")>
    <InlineData("GMT Daylight Time", "GMT Standard Time")>
    <InlineData("Indian Standard", "India Standard Time")>
    <InlineData("New Zealand Daylight", "New Zealand Standard Time")>
    <InlineData("Pacific Standard", "Pacific Standard Time")>
    <InlineData("Australian Western Std", "W. Australia Standard Time")>
    <InlineData("Brasilia Standard Time", "E. South America Standard Time")>
    <InlineData("Coordinated Universal", "UTC")>
    <InlineData("Pakistan Standard", "Pakistan Standard Time")>
    <InlineData("China Standard", "China Standard Time")>
    <InlineData("Japan Standard", "Tokyo Standard Time")>
    <InlineData("Korea Standard", "Korea Standard Time")>
    <InlineData("Western Indonesian", "SE Asia Standard Time")>
    <InlineData("Mitteleuropäische Zeit", "W. Europe Standard Time")>
    <InlineData("Moscow", "Russian Standard Time")>
    <InlineData("UTC-11", "UTC-11")>
    Public Sub CalculateTimeZone_ResolvesKnownNames(value As String, expectedId As String)
        Dim zone As TimeZoneInfo = CalculateTimeZone(timeZoneName:=value)

        zone.Should().NotBeNull()
        zone.Id.Should().Be(expected:=expectedId)
    End Sub

    <Fact>
    Public Sub CalculateTimeZone_SelectedAustralianZoneUsesItsSeasonalRules()
        Dim mappings As New Dictionary(Of String, String)(Comparer) From {
            {"Australian Eastern Std", "AUS Eastern Standard Time"}}
        Dim zone As TimeZoneInfo = CalculateTimeZone(timeZoneName:="Australian Eastern Std", mappings)
        Dim summer As New Date(year:=2026,
                               month:=1,
                               day:=15,
                               hour:=0,
                               minute:=0,
                               second:=0,
                               kind:=DateTimeKind.Utc)
        Dim winter As New Date(year:=2026,
                               month:=7,
                               day:=15,
                               hour:=0,
                               minute:=0,
                               second:=0,
                               kind:=DateTimeKind.Utc)

        zone.GetUtcOffset(dateTime:=summer).Should().Be(expected:=TimeSpan.FromHours(value:=11))
        zone.GetUtcOffset(dateTime:=winter).Should().Be(expected:=TimeSpan.FromHours(value:=10))
    End Sub

    <Fact>
    Public Sub SavedEuropeanSummerName_UsesEachTimestampSeason()
        Dim mappings As New Dictionary(Of String, String)(Comparer) From {
            {"Central European Summer Time", "W. Europe Standard Time"}}
        Dim zone As TimeZoneInfo = CalculateTimeZone(timeZoneName:="Central European Summer Time", mappings)
        Dim winter As New DateTimeOffset(year:=2025, month:=1, day:=15, hour:=12, minute:=0, second:=0,
                                         offset:=TimeSpan.Zero)
        Dim summer As New DateTimeOffset(year:=2025, month:=7, day:=15, hour:=12, minute:=0, second:=0,
                                         offset:=TimeSpan.Zero)

        GetTimeZoneNameAtTime(zone, timestamp:=winter).Should().Be(expected:=zone.StandardName)
        GetTimeZoneNameAtTime(zone, timestamp:=summer).Should().Be(expected:=zone.DaylightName)
        TimeZoneInfo.ConvertTime(dateTimeOffset:=winter, destinationTimeZone:=zone).Offset.Should().
            Be(expected:=TimeSpan.FromHours(value:=1))
        TimeZoneInfo.ConvertTime(dateTimeOffset:=summer, destinationTimeZone:=zone).Offset.Should().
            Be(expected:=TimeSpan.FromHours(value:=2))
        ParseDateStrInZone(s:="2025-01-15T12:00:00Z", zone).Should().
            Be(expected:=New Date(year:=2025,
                                  month:=1,
                                  day:=15,
                                  hour:=13,
                                  minute:=0,
                                  second:=0))
        ParseDateStrInZone(s:="2025-07-15T12:00:00Z", zone).Should().
            Be(expected:=New Date(year:=2025,
                                  month:=7,
                                  day:=15,
                                  hour:=14,
                                  minute:=0,
                                  second:=0))
        ParseDateStrInZone(s:="2025-07-15T14:00:00+02:00", zone).Should().
            Be(expected:=New Date(year:=2025,
                                  month:=7,
                                  day:=15,
                                  hour:=14,
                                  minute:=0,
                                  second:=0))
        ParseDateStrInZone(s:="2025-07-15T12:00:00", zone).Should().
            Be(expected:=New Date(year:=2025,
                                  month:=7,
                                  day:=15,
                                  hour:=12,
                                  minute:=0,
                                  second:=0))
    End Sub

    <Fact>
    Public Sub ParseDateStrInZone_OffsetFreeFraction_RemainsUnspecifiedPumpTime()
        Dim zone As TimeZoneInfo = TimeZoneInfo.CreateCustomTimeZone(id:="Pump UTC+3",
                                                                     baseUtcOffset:=TimeSpan.FromHours(value:=3),
                                                                     displayName:="Pump UTC+3",
                                                                     standardDisplayName:="Pump UTC+3")
        Dim result As Date = ParseDateStrInZone(s:="2026-12-24T12:24:55.167", zone)

        result.Should().Be(expected:=New Date(year:=2026,
                                              month:=12,
                                              day:=24,
                                              hour:=12,
                                              minute:=24,
                                              second:=55,
                                              millisecond:=167))
        result.Kind.Should().Be(expected:=DateTimeKind.Unspecified)
    End Sub

    <Theory>
    <InlineData("Australian Eastern Standard Time")>
    <InlineData("Australian Eastern Std")>
    <InlineData("Australian Eastern Dst")>
    <InlineData("Central European")>
    <InlineData("Samoa Standard")>
    <InlineData("Hawaii-Aleutian Standard")>
    <InlineData("unrecognized time zone")>
    <InlineData("")>
    Public Sub CalculateTimeZone_UnknownOrAmbiguous_DoesNotGuess(value As String)
        CalculateTimeZone(timeZoneName:=value).Should().BeNull()
    End Sub

    <Fact>
    Public Sub CalculateTimeZone_UserChoiceOverridesAutomaticMapping()
        Dim mappings As New Dictionary(Of String, String)(Comparer) From {
            {"GMT Daylight Time", "Israel Standard Time"}}

        Dim zone As TimeZoneInfo = CalculateTimeZone(timeZoneName:="gmt daylight time", mappings)

        zone.Id.Should().Be(expected:="Israel Standard Time")
    End Sub

    <Fact>
    Public Sub LoadTimeZoneMappings_InvalidFileIsRejected()
        Dim path1 As String =
            Path.Combine(Path.GetTempPath(), $"CareLinkTimeZones-{Guid.NewGuid():N}.json")
        Try
            File.WriteAllText(path:=path1, contents:="{not-json")
            Dim act As Action =
                Sub()
                    LoadTimeZoneMappings(path:=path1)
                End Sub

            act.Should().Throw(Of JsonException)()
            File.ReadAllText(path:=path1).Should().Be(expected:="{not-json")
        Finally
            If File.Exists(path:=path1) Then
                File.Delete(path:=path1)
            End If
        End Try
    End Sub

    <Fact>
    Public Sub TimeZoneMappings_SavedSelectionsRoundTrip()
        Dim folder As String =
            Path.Combine(Path.GetTempPath(), $"CareLinkTimeZones-{Guid.NewGuid():N}")
        Dim path1 As String = Path.Combine(folder, "mappings.json")
        Try
            Dim mappings As New Dictionary(Of String, String)(Comparer) From {
                {"Australian Eastern Std", "E. Australia Standard Time"},
                {"unrecognized", "Israel Standard Time"}}
            SaveTimeZoneMappings(path:=path1, mappings)

            Dim loaded As Dictionary(Of String, String) = LoadTimeZoneMappings(path1)
            loaded.Should().HaveCount(expected:=2)
            loaded(key:="australian eastern std").Should().Be(expected:="E. Australia Standard Time")
            CalculateTimeZone(timeZoneName:="unrecognized", mappings:=loaded).Id.Should().Be(expected:="Israel Standard Time")
        Finally
            If File.Exists(path:=path1) Then
                File.Delete(path:=path1)
            End If
            If Directory.Exists(path:=folder) Then
                Directory.Delete(path:=folder)
            End If
        End Try
    End Sub

End Class
