' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.ComponentModel.DataAnnotations.Schema
Imports System.Text.Json.Serialization

''' <summary>
'''  Represents an insulin marker record, containing details about insulin
'''  delivery events such as bolus, extended bolus, and related metadata.
''' </summary>
Public Class Insulin

    ''' <summary>
    '''  Initializes a new instance of the <see cref="Insulin"/>
    '''  class using a marker entry and record number.
    ''' </summary>
    ''' <param name="item">The marker entry containing insulin event data.</param>
    ''' <param name="recordNumber">The record number for this insulin entry.</param>
    Public Sub New(item As Marker, recordNumber As Integer)
        Me.RecordNumber = recordNumber
        Me.Type = item.Type
        Me.Kind = "Marker"
        Me.ActivationType = item.Data.DataValues.ActivationType
        Me.TimestampAsString = item.TimestampAsString
        Me.DisplayTimeAsString = item.DisplayTimeAsString
        With item.Data.DataValues
            Me.ProgrammedFastAmount = .ProgrammedFastAmount.RoundToStep()
            Me.DeliveredFastAmount = .DeliveredFastAmount.RoundToStep()
            Me.Completed = .Completed
            Me.BolusType = .BolusType
            Me.ProgrammedExtendedAmount = .ProgrammedExtendedAmount.RoundToStep()
            Me.DeliveredExtendedAmount = .DeliveredExtendedAmount.RoundToStep()
            Me.ProgrammedDuration = .ProgrammedDuration
            Me.EffectiveDuration = .EffectiveDuration
            Me.InsulinType = .InsulinType
        End With

        If Me.InsulinType.EqualsNoCase(b:="Unknown") AndAlso CurrentUser IsNot Nothing Then
            Me.InsulinType = CurrentUser.InsulinTypeName
        End If
    End Sub

    ''' <summary>
    '''  Gets or sets the record number for this insulin entry.
    ''' </summary>
    <DisplayName("Record Number")>
    <Column(Order:=0, TypeName:=NameOf(RecordNumber))>
    <JsonPropertyName("recordNumber")>
    Public Property RecordNumber As Integer

    ''' <summary>
    '''  Gets or sets the type of the marker.
    ''' </summary>
    <DisplayName("Type")>
    <Column(Order:=1, TypeName:=NameOf([Int32]))>
    <JsonPropertyName("type")>
    Public Property Type As String

    ''' <summary>
    '''  Gets the kind of the record, always "Marker".
    ''' </summary>
    <DisplayName("Kind")>
    <Column(Order:=2, TypeName:=NameOf([String]))>
    <JsonPropertyName("kind")>
    Public ReadOnly Property Kind As String

    ''' <summary>
    '''  Gets or sets the timestamp as a string from the pump.
    ''' </summary>
    <DisplayName("Timestamp From Pump")>
    <Column(Order:=3, TypeName:="String")>
    <JsonPropertyName("timestamp")>
    Public Property TimestampAsString As String

    ''' <summary>
    '''  Gets the timestamp as a <see cref="Date"/> object,
    '''  parsed from <see cref="TimestampAsString"/>.
    ''' </summary>
    <DisplayName("Timestamp As Date")>
    <Column(Order:=4, TypeName:="Date")>
    <JsonPropertyName("timestampAsDate")>
    Public ReadOnly Property Timestamp As Date
        Get
            Return Me.TimestampAsString.TryParseDateStr()
        End Get
    End Property

    ''' <summary>
    '''  Gets or sets the display time as a string from the pump.
    ''' </summary>
    <DisplayName("Display Time From Pump")>
    <Column(Order:=5, TypeName:="String")>
    <JsonPropertyName("displayTime")>
    Public Property DisplayTimeAsString As String

    ''' <summary>
    '''  Gets the display time as a <see cref="Date"/> object,
    '''  parsed from <see cref="DisplayTimeAsString"/>.
    ''' </summary>
    <DisplayName("Display Time As Date")>
    <Column(Order:=6, TypeName:="Date")>
    <JsonPropertyName("displayTimeAsDate")>
    Public ReadOnly Property DisplayTime As Date
        Get
            Return Me.DisplayTimeAsString.TryParseDateStr()
        End Get
    End Property

    ''' <summary>
    '''  Gets or sets the activation type for the insulin event.
    ''' </summary>
    <DisplayName("Activation Type")>
    <Column(Order:=7, TypeName:=NameOf([String]))>
    <JsonPropertyName("activationType")>
    Public Property ActivationType As String

    ''' <summary>
    '''  Gets or sets the bolus type for the insulin event.
    ''' </summary>
    <DisplayName("Bolus Type")>
    <Column(Order:=8, TypeName:=NameOf([String]))>
    <JsonPropertyName("bolusType")>
    Public Property BolusType As String

    ''' <summary>
    '''  Gets or sets the programmed extended amount of insulin (units).
    ''' </summary>
    <DisplayName("Programmed Extended Amount")>
    <Column(Order:=9, TypeName:=NameOf([Single]))>
    <JsonPropertyName("programmedExtendedAmount")>
    Public Property ProgrammedExtendedAmount As Single

    ''' <summary>
    '''  Gets or sets the delivered extended amount of insulin (units).
    ''' </summary>
    <DisplayName("Delivered Extended Amount")>
    <Column(Order:=10, TypeName:=NameOf([Single]))>
    <JsonPropertyName("deliveredExtendedAmount")>
    Public Property DeliveredExtendedAmount As Single

    ''' <summary>
    '''  Gets or sets the programmed duration for the extended bolus (minutes).
    ''' </summary>
    <DisplayName("Programmed Duration")>
    <Column(Order:=11, TypeName:=NameOf([Int32]))>
    <JsonPropertyName("programmedDuration")>
    Public Property ProgrammedDuration As Integer

    ''' <summary>
    '''  Gets or sets the effective duration for the extended bolus (minutes).
    ''' </summary>
    <DisplayName("Effective Duration")>
    <Column(Order:=12, TypeName:=NameOf([Int32]))>
    <JsonPropertyName("effectiveDuration")>
    Public Property EffectiveDuration As Integer

    ''' <summary>
    '''  Gets or sets the programmed fast (immediate) amount of insulin (units).
    ''' </summary>
    <DisplayName("Programmed Fast Amount")>
    <Column(Order:=13, TypeName:=NameOf([Single]))>
    <JsonPropertyName("programmedFastAmount")>
    Public Property ProgrammedFastAmount As Single

    ''' <summary>
    '''  Gets or sets the delivered fast (immediate) amount of insulin (units).
    ''' </summary>
    <DisplayName("Delivered Fast Amount")>
    <Column(Order:=14, TypeName:=NameOf([Single]))>
    <JsonPropertyName("deliveredFastAmount")>
    Public Property DeliveredFastAmount As Single

    ''' <summary>
    '''  Gets the safe meal reduction value, representing the difference between expected
    '''  and programmed bolus if applicable.
    ''' </summary>
    <DisplayName("Safe Meal Reduction")>
    <Column(Order:=15, TypeName:=NameOf([Single]))>
    <JsonPropertyName("safeMealReduction")>
    Public ReadOnly Property SafeMealReduction As Single
        Get
            If {"RECOMMENDED", "UNDETERMINED"}.Contains(value:=Me.ActivationType) Then
                Dim meal As Meal = Nothing
                If Meal.TryGetMealRecord(Me.Timestamp, meal) Then
                    Dim forTime As TimeOnly = TimeOnly.FromDateTime(meal.Timestamp)
                    Dim cRatio As Single = CurrentUser.GetCarbRatio(forTime)
                    Dim expectedBolus As Single = meal.Amount / cRatio
                    If expectedBolus - GetMinBasal() > Me.ProgrammedFastAmount Then
                        Return (expectedBolus - Me.ProgrammedFastAmount).RoundToStep()
                    End If
                End If
            End If
            Return 0
        End Get
    End Property

    ''' <summary>
    '''  Gets or sets a value indicating whether the insulin delivery was completed.
    ''' </summary>
    <DisplayName("Completed")>
    <Column(Order:=16, TypeName:=NameOf([Boolean]))>
    <JsonPropertyName("completed")>
    Public Property Completed As Boolean

    ''' <summary>
    '''  Gets or sets the type of insulin used for this event.
    ''' </summary>
    <DisplayName("Insulin Type")>
    <Column(Order:=17, TypeName:=NameOf([String]))>
    <JsonPropertyName("insulinType")>
    Public Property InsulinType As String

    ''' <summary>
    '''  Gets the OA date/time representation of the timestamp.
    ''' </summary>
    Public Function GetOaDateTime() As OADate
        Return New OADate(asDate:=Me.Timestamp)
    End Function

End Class
