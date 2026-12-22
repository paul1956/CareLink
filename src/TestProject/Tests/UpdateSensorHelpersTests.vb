' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class UpdateSensorHelpersTests

    <Theory>
    <InlineData(0, 0, "", "Expired", ImageEnum.SensorExpired)>
    <InlineData(0, 1, "0", "1" & vbCrLf & "minute", ImageEnum.SensorLifeNotOK)>
    <InlineData(0, 59, "0", "59" & vbCrLf & "minutes", ImageEnum.SensorLifeNotOK)>
    <InlineData(0, 60, "0", "60" & vbCrLf & "minutes", ImageEnum.SensorLifeNotOK)>
    <InlineData(1, 60, "", "1 hr left" & vbCrLf & "in grace period", ImageEnum.SensorExpiringSoon)>
    <InlineData(2, 120, "", "2 hrs left" & vbCrLf & "in grace period", ImageEnum.SensorExpiringSoon)>
    <InlineData(23, 1439, "", "23 hrs left" & vbCrLf & "in grace period", ImageEnum.SensorExpiringSoon)>
    <InlineData(24, 1440, "0", "0 mins" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(24, 1441, "0", "1 min" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(24, 1499, "0", "59 mins" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(25, 1500, "1", "1 hr" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(47, 2820, "1", "23 hrs" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(48, 2880, "1", "1 day" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(49, 2940, "2", "1 day, 1 hr" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period",
                ImageEnum.SensorLifeOK)>
    <InlineData(359, 21540, "14", "13 days, 23 hrs" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period",
                ImageEnum.SensorLifeOK)>
    <InlineData(360, 21600, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(361, 21660, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(-1, 0, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, -1, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, Nothing, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(1, Nothing, "", "1 hr left" & vbCrLf & "in grace period", ImageEnum.SensorExpiringSoon)>
    <InlineData(24, Nothing, "0", "0 hrs" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    <InlineData(24, 1500, "0", "0 hrs" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period", ImageEnum.SensorLifeOK)>
    Public Sub GetSimpleraSensorLife_FormatsEachBoundary(sensorDurationHours As Integer,
                                                         sensorDurationMinutes As Integer?,
                                                         expectedDays As String,
                                                         expectedTime As String,
                                                         expectedImage As ImageEnum)
        Dim display As SensorLifeDisplay = GetSimpleraSensorLife(sensorDurationHours, sensorDurationMinutes)

        display.DaysLeft.Should().Be(expected:=expectedDays)
        display.TimeLeft.Should().Be(expected:=expectedTime)
        display.ImageId.Should().Be(expected:=expectedImage)
    End Sub

    <Theory>
    <InlineData(-1, Nothing, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, Nothing, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, 0, "", "Expired", ImageEnum.SensorExpired)>
    <InlineData(0, 1, "0", "1" & vbCrLf & "minute", ImageEnum.SensorLifeNotOK)>
    <InlineData(1, 60, "<1", "1" & vbCrLf & "Hour", ImageEnum.SensorLifeNotOK)>
    <InlineData(23, 1380, "<1", "23" & vbCrLf & "Hours", ImageEnum.SensorLifeNotOK)>
    <InlineData(24, 1440, "1", "1 Day", ImageEnum.SensorLifeOK)>
    <InlineData(25, 1500, "2", "2 Days", ImageEnum.SensorLifeOK)>
    <InlineData(167, 10020, "7", "7 Days", ImageEnum.SensorLifeOK)>
    <InlineData(168, 10080, "~7", "7 Days", ImageEnum.SensorLifeOK)>
    <InlineData(254, 15240, "~7", "7 Days", ImageEnum.SensorLifeOK)>
    <InlineData(255, 15300, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    Public Sub GetG4SensorLife_FormatsEachBoundary(sensorDurationHours As Integer,
                                                   sensorDurationMinutes As Integer?,
                                                   expectedDays As String,
                                                   expectedTime As String,
                                                   expectedImage As ImageEnum)
        Dim display As SensorLifeDisplay = GetG4SensorLife(sensorDurationHours, sensorDurationMinutes)

        display.DaysLeft.Should().Be(expected:=expectedDays)
        display.TimeLeft.Should().Be(expected:=expectedTime)
        display.ImageId.Should().Be(expected:=expectedImage)
    End Sub

    <Theory>
    <InlineData(-1, Nothing, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, Nothing, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(0, 0, "", "Expired", ImageEnum.SensorExpired)>
    <InlineData(0, 60, "0", "60" & vbCrLf & "minutes", ImageEnum.SensorLifeNotOK)>
    <InlineData(1, 60, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(24, 1440, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    <InlineData(25, 1500, "2", "1 day" & vbCrLf & "1 hr" & vbCrLf & "left", ImageEnum.SensorLifeOK)>
    <InlineData(48, 2880, "2", "2 days" & vbCrLf & "left", ImageEnum.SensorLifeOK)>
    <InlineData(359, 21540, "15", "14 days" & vbCrLf & "23 hrs" & vbCrLf & "left", ImageEnum.SensorLifeOK)>
    <InlineData(360, 21600, "", "Unknown", ImageEnum.SensorExpirationUnknown)>
    Public Sub GetInstinctSensorLife_FormatsEachBoundary(sensorDurationHours As Integer,
                                                         sensorDurationMinutes As Integer?,
                                                         expectedDays As String,
                                                         expectedTime As String,
                                                         expectedImage As ImageEnum)
        Dim display As SensorLifeDisplay = GetInstinctSensorLife(sensorDurationHours, sensorDurationMinutes)

        display.DaysLeft.Should().Be(expected:=expectedDays)
        display.TimeLeft.Should().Be(expected:=expectedTime)
        display.ImageId.Should().Be(expected:=expectedImage)
    End Sub

    <Theory>
    <InlineData(True)>
    <InlineData(False)>
    Public Sub UpdateSensorLife_WithoutCgm_ShowsUnknown(conduitInRange As Boolean)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim previousPatient As PatientDataInfo = PatientData
                Try
                    PatientData = New PatientDataInfo With {.ConduitInRange = conduitInRange, .CgmInfo = Nothing}
                    Using owner As New Form1()
                        owner.UpdateSensorLife()
                        owner.SensorDaysLeftLabel.Text.Should().BeEmpty()
                        owner.SensorTimeLeftLabel.Text.Should().Be(expected:="Unknown")
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    PatientData = previousPatient
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

    <Theory>
    <InlineData(Nothing, "DISPOSABLE", "1", "1 day" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period")>
    <InlineData(" MMT-8602 ", "OTHER", "1", "1 day" & vbCrLf & "+ 24 hour" & vbCrLf & "grace period")>
    <InlineData(Nothing, "OTHER", "2", "2 days" & vbCrLf & "left")>
    <InlineData("OTHER", Nothing, "2", "2 Days")>
    Public Sub UpdateSensorLife_AppliesTheSelectedSensorDisplay(sensorProductModel As String,
                                                                 sensorType As String,
                                                                 expectedDays As String,
                                                                 expectedTime As String)
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim previousPatient As PatientDataInfo = PatientData
                Try
                    PatientData = New PatientDataInfo With {
                        .ConduitInRange = True,
                        .CgmInfo = New CgmInfo With {.SensorProductModel = sensorProductModel, .SensorType = sensorType},
                        .SensorDurationHours = 48,
                        .SensorDurationMinutes = 2880}
                    Using owner As New Form1()
                        owner.UpdateSensorLife()
                        owner.SensorDaysLeftLabel.Text.Should().Be(expected:=expectedDays)
                        owner.SensorTimeLeftLabel.Text.Should().Be(expected:=expectedTime)
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    PatientData = previousPatient
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

End Class
