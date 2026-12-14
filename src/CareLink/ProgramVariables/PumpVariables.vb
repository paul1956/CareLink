' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json

Public Module PumpVariables

#Region "Lists"

    Friend ReadOnly Property BasalList As New List(Of Basal) From {New Basal}
    Friend ReadOnly Property BasalPerHourList As New List(Of BasalPerHour)
    Friend Property LimitRecordsList As New List(Of Limit)
    Friend Property s_pumpBannerStateValue As New List(Of Dictionary(Of String, String))
    Friend Property s_sgRecords As New List(Of SG)

#Region "Markers"

    Friend ReadOnly Property AllMarkers As New List(Of Marker)
    Friend ReadOnly Property AutoBasalDeliveryMarkers As New List(Of AutoBasalDelivery)
    Friend ReadOnly Property AutoModeStatusMarkers As New List(Of AutoModeStatus)
    Friend ReadOnly Property BgReadingMarkers As New List(Of BgReading)
    Friend ReadOnly Property CalibrationMarkers As New List(Of Calibration)
    Friend ReadOnly Property InsulinMarkers As New List(Of Insulin)
    Friend ReadOnly Property ListOfSummaryRecords As New List(Of SummaryRecord)
    Friend ReadOnly Property MealMarkers As New List(Of Meal)
    Friend ReadOnly Property OtherMarkers As New List(Of Marker)
    Friend ReadOnly Property SuspendedMarkers As New List(Of LowGlucoseSuspended)
    Friend ReadOnly Property TimeChangeMarkers As New List(Of TimeChange)

#End Region ' Markers

#End Region ' Lists

    Friend s_activeInsulin As ActiveInsulin
    Friend s_autoModeReadinessState As SummaryRecord
    Friend s_circularOADateBuffer As New CircularOADateBuffer(initialCapacity:=288)
    Friend s_lastMedicalDeviceDataUpdateServerEpoch As Long

    ' Fingerprint of the notification history
    Friend s_lastNotificationHash As String = String.Empty

    ' Fingerprint of the SG readings, see PatientDataFingerprint
    Friend s_lastSgValue As Single = 0

    ' Fingerprint of the non-volatile data
    Friend s_lastStableDataHash As String = String.Empty

    Friend s_lastSgHash As String = String.Empty

    ' Do not replace this, it is used in the UI
    Friend s_notificationHistoryValue As Dictionary(Of String, String)

    Friend s_suspendedSince As String = "???"
    Friend s_systemStatusTimeRemaining As TimeSpan
    Friend s_timeToNextCalibrationMinutes As Short ' Do not replace this, it is used in the UI
    Friend s_timeWithMinuteFormat As String
    Friend s_timeWithoutMinuteFormat As String

#Region "Manually Computed"

    Friend s_totalAutoCorrection As Single
    Friend s_totalBasal As Single
    Friend s_totalCarbs As Single
    Friend s_totalDailyDose As Single
    Friend s_totalManualBolus As Single

#End Region ' Manually computed

    ''' <summary>
    '''  Occurs after live data has been stored in <see cref="PatientDataElement"/>.
    ''' </summary>
    Public Event PatientDataElementUpdated()

    Public Property InAutoMode As Boolean

    Public Property PatientData As PatientDataInfo

    Public Property PatientDataElement As JsonElement

    Public Property PreviousPatientDataElement As JsonElement

    Public Property ProgramInitialized As Boolean = False

    Public Function GetCarbDefaultUnit() As String
        Return "Grams"
    End Function

    ''' <summary>
    '''  Raises <see cref="PatientDataElementUpdated"/>.
    ''' </summary>
    Public Sub NotifyPatientDataElementUpdated()
        RaiseEvent PatientDataElementUpdated()
    End Sub

End Module
