' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.ComponentModel.DataAnnotations.Schema
Imports System.Globalization
Imports System.Text.Json.Serialization

Public Class SG

    Private _sensorState As String
    Private _sg As Single

    Public Sub New()
    End Sub

    Public Sub New(json As Dictionary(Of String, String), index As Integer)
        Try
            Dim value1 As String = json(key:=NameOf(Sg))
            Me.Sg = If(value1 = "0" OrElse value1 = "NaN",
                       Nothing,
                       json(key:=NameOf(Sg)).ParseSingle().RoundSg())
            If json.Count >= 5 Then
                Me.SensorState = json(key:=NameOf(SensorState))
                Me.TimestampAsString = json(key:=NameOf(Me.Timestamp))
                Dim value As String = "False"
                Me.TimeChange = json.TryGetValue(key:=NameOf(TimeChange), value) AndAlso CBool(value)
            End If
            Dim isBackfillString As String = Nothing
            Me.IsBackfill =
                json.TryGetValue(key:=NameOf(IsBackfill), value:=isBackfillString) AndAlso CBool(isBackfillString)
            Me.Kind = json(key:=NameOf(Kind))
            Me.RecordNumber = index + 1
            Me.Version = CInt(json(key:=NameOf(Version)))
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    <DisplayName("Record Number")>
    <Column(Order:=0, TypeName:=NameOf(RecordNumber))>
    Public Property RecordNumber As Integer

    <DisplayName("Kind")>
    <Column(Order:=1, TypeName:=NameOf([String]))>
    <JsonPropertyName("kind")>
    Public Property Kind As String

    <DisplayName("Version")>
    <Column(Order:=2, TypeName:=NameOf([Int32]))>
    <JsonPropertyName("version")>
    Public Property Version As Integer

    <DisplayName("Sensor Glucose (sg)")>
    <Column(Order:=3, TypeName:=NameOf([Single]))>
    <JsonPropertyName("sg")>
    Public Property Sg As Single
        Get
            Return _sg
        End Get
        Set
            _sg = If(Value.IsSgInvalid,
                     0,
                     Value)
        End Set
    End Property

    <DisplayName("Sensor Glucose (mg/dL)")>
    <Column(Order:=4, TypeName:=NameOf([Single]))>
    Public ReadOnly Property SgMgdL As Single
        Get
            If _sg.IsSgInvalid Then Return 0
            Return _sg
        End Get
    End Property

    <DisplayName("Sensor Glucose (mmol/L)")>
    <Column(Order:=5, TypeName:=NameOf([Single]))>
    Public ReadOnly Property SgMmolL As Single
        Get
            If _sg.IsSgInvalid Then Return 0
            Return (_sg / MmolLUnitsDivisor).RoundSg()
        End Get
    End Property

    <DisplayName("Timestamp From Pump")>
    <Column(Order:=6, TypeName:="Date")>
    <JsonPropertyName("timestamp")>
    Public Property TimestampAsString As String

    <DisplayName("Timestamp As Date")>
    <Column(Order:=7, TypeName:="Date")>
    <JsonPropertyName("timestampAsDate")>
    Public ReadOnly Property Timestamp As Date
        Get
            Return Me.TimestampAsString.TryParseDateStr()
        End Get
    End Property

    <DisplayName("Time Change")>
    <Column(Order:=8, TypeName:=NameOf([Boolean]))>
    <JsonPropertyName("timeChange")>
    Public Property TimeChange As Boolean

    <DisplayName("Is Backfill")>
    <Column(Order:=9, TypeName:=NameOf([Boolean]))>
    <JsonPropertyName("isBackfill")>
    Public Property IsBackfill As Boolean

    <DisplayName("Sensor State")>
    <Column(Order:=10, TypeName:=NameOf([String]))>
    <JsonPropertyName("sensorState")>
    Public Property SensorState As String
        Get
            Return _sensorState
        End Get
        Set
            _sensorState = If(Value, EmptyString)
        End Set
    End Property

    <DisplayName("Sensor Message")>
    <Column(Order:=11, TypeName:=NameOf([String]))>
    Public ReadOnly Property Message As String
        Get
            _sensorState = If(_sensorState, EmptyString)
            Return FormatSensorMessage(key:=_sensorState, truncate:=False)
        End Get
    End Property

    ''' <summary>
    '''  Translates the sensor state message based on the <see langword="key"/>.
    '''  If the sensor state is not recognized, it will return the state
    '''  as a title-cased string.
    '''  If debugging is enabled, it will show a message box with the unknown sensor state.
    '''  If the sensor state message contains an ellipsis ("..."),
    '''  it will truncate the message to the first line.
    ''' </summary>
    ''' <param name="key">The key for the sensor state message.</param>
    ''' <param name="truncate">
    '''  If <see langword="True"/> the message will be truncated to the first line.
    ''' </param>
    ''' <returns>
    '''  A string representing the translated sensor state message.
    ''' </returns>
    Public Shared Function FormatSensorMessage(
        key As String,
        Optional truncate As Boolean = False) As String

        If String.IsNullOrWhiteSpace(value:=key) Then
            Return ""
        End If
        Dim value As String = EmptyString
        If s_sensorMessages.TryGetValue(key, value) Then
            Dim startIndex As Integer =
                value.IndexOf(value:="mg/dL", startIndex:=0, ComparisonType)
            If startIndex > 0 AndAlso NativeMmolL Then
                startIndex -= 3
                Dim sgValue As Single =
                    value.Substring(startIndex, length:=2).ParseSingle()
                sgValue /= MmolLUnitsDivisor
                value = $"{value.Substring(startIndex:=0, length:=startIndex)}{sgValue.RoundSg()} mmol/L"
            End If
            If Not truncate Then
                Return value
            End If
            Dim line1 As String = value.Split(separator:=".")(0)
            Return If(value.Contains(value:="..."),
                      $"{line1}...",
                      line1)
        Else
            If Debugger.IsAttached Then
                Debugger.Break()
                Dim stackFrame As New StackFrame(skipFrames:=0, needFileInfo:=True)
                MsgBox(
                    heading:=$"{PatientData.SensorState} is unknown sensor message",
                    prompt:=EmptyString,
                    buttonStyle:=MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation,
                    title:=GetTitleFromStack(stackFrame))
            End If
            Return If(value Is Nothing,
                      "Unknown",
                      value.ToTitle)
        End If

    End Function

    ''' <summary>
    '''  Determines whether the SG record is valid based on its glucose value or timestamp.
    ''' </summary>
    ''' <returns>
    '''  <see langword="True"/> if the glucose value is valid or the timestamp is not the minimum date;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Public Function IsValid() As Boolean
        Return Me.Sg.IsSgValid AndAlso Me.Timestamp <> Date.MinValue
    End Function

    ''' <summary>
    '''  Gets the OADate representation of the <see cref="Timestamp"/> property.
    ''' </summary>
    ''' <returns>
    '''  An <see cref="OADate"/> obj representing the <see cref="Timestamp"/> property.
    ''' </returns>
    Public Function GetOaDateTime() As OADate
        Return New OADate(asDate:=Me.Timestamp)
    End Function

    ''' <summary>
    '''  Gets the format string for the sensor glucose value based
    '''  on the native mmol/L setting.
    ''' </summary>
    ''' <returns>
    '''  A format string for displaying the sensor glucose value.
    ''' </returns>
    Public Overrides Function ToString() As String
        Dim value As Single = If(NativeMmolL,
                                 Me.SgMmolL,
                                 Me.SgMgdL)
        Return value.ToString(format:=GetSgFormat(NativeMmolL), provider:=CultureInfo.CurrentUICulture)
    End Function

End Class
