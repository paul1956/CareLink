' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class DayNightLimitMarkerTests

    <Fact>
    Public Sub Markers_AreAtDayAndNightStartTimes()
        Dim limit As New Limit With {
            .isHighDayNightEnabled = True,
            .HighDayStartsAt = 11 * 60,
            .HighNightStartsAt = 2 * 60,
            .HighLimit = 250,
            .NightHighLimit = 300}

        Dim rangeStart As New Date(year:=2024,
                                   month:=1,
                                   day:=1,
                                   hour:=3,
                                   minute:=0,
                                   second:=0)
        Dim rangeEnd As New Date(year:=2024,
                                 month:=1,
                                 day:=2,
                                 hour:=2,
                                 minute:=55,
                                 second:=0)

        Dim markers As List(Of DayNightInfo) =
            GetDayNightLimitMarkers(limit,
                                    high:=True,
                                    rangeStart,
                                    rangeEnd)

        markers.Should().Equal(
         New DayNightInfo(position:=New Date(year:=2024,
                                                     month:=1,
                                                     day:=1,
                                                     hour:=11,
                                                     minute:=0,
                                                     second:=0),
                                    value:=250.0F,
                                    isDay:=True),
            New DayNightInfo(position:=New Date(year:=2024,
                                                month:=1,
                                                day:=2,
                                                hour:=2,
                                                minute:=0,
                                                second:=0),
                             value:=300.0F,
                             isDay:=False))
    End Sub

    <Fact>
    Public Sub Markers_UseLowLimitSettingsAndSkipDisabledLines()
        Dim limit As New Limit With {
            .isHighDayNightEnabled = True,
            .isLowDayNightEnabled = False,
            .LowDayStartsAt = 6 * 60,
            .LowNightStartsAt = 22 * 60,
            .LowLimit = 70,
            .NightLowLimit = 80}

        Dim rangeStart As New Date(year:=2024,
                                   month:=1,
                                   day:=1,
                                   hour:=3,
                                   minute:=0,
                                   second:=0)
        Dim rangeEnd As New Date(year:=2024,
                                 month:=1,
                                 day:=2,
                                 hour:=2,
                                 minute:=55,
                                 second:=0)

        GetDayNightLimitMarkers(limit,
                                high:=False,
                                rangeStart,
                                rangeEnd).
            Should().BeEmpty()

        limit.isLowDayNightEnabled = True
        GetDayNightLimitMarkers(limit,
                                high:=False,
                                rangeStart,
                                rangeEnd).
            Should().Equal(
                New DayNightInfo(position:=New Date(year:=2024,
                                                            month:=1,
                                                            day:=1,
                                                            hour:=6,
                                                            minute:=0,
                                                            second:=0),
                                         value:=70.0F,
                                         isDay:=True),
                New DayNightInfo(position:=New Date(year:=2024,
                                                    month:=1,
                                                    day:=1,
                                                    hour:=22,
                                                    minute:=0,
                                                    second:=0),
                                 value:=80.0F,
                                 isDay:=False))
    End Sub

    <Fact>
    Public Sub Markers_ExcludeStartTimesOutsideRange()
        Dim limit As New Limit With {
            .isHighDayNightEnabled = True,
            .HighDayStartsAt = 11 * 60,
            .HighNightStartsAt = 2 * 60,
            .HighLimit = 250,
            .NightHighLimit = 300
        }
        Dim rangeStart As New Date(year:=2024,
                                   month:=1,
                                   day:=1,
                                   hour:=12,
                                   minute:=0,
                                   second:=0)
        Dim rangeEnd As New Date(year:=2024,
                                 month:=1,
                                 day:=1,
                                 hour:=20,
                                 minute:=0,
                                 second:=0)

        GetDayNightLimitMarkers(limit,
                                high:=True,
                                rangeStart,
                                rangeEnd).
            Should().BeEmpty()
    End Sub

End Class
