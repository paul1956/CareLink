' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.ComponentModel.DataAnnotations.Schema
Imports System.Globalization
Imports System.Text.Json.Serialization

Public Class LastSG

    <DisplayName("Kind")>
    <Column(Order:=1, TypeName:=NameOf([String]))>
    <JsonPropertyName("kind")>
    Public Property Kind As String

    <DisplayName("Version")>
    <Column(Order:=2, TypeName:=NameOf([String]))>
    <JsonPropertyName("version")>
    Public Property Version As Integer

    <DisplayName("Sensor Glucose (sg)")>
    <Column(Order:=3, TypeName:=NameOf([Single]))>
    <JsonPropertyName("sg")>
    Public Property Sg As Single

    <DisplayName("Sensor Glucose (mg/dL)")>
    <Column(Order:=4, TypeName:=NameOf([Single]))>
    Public ReadOnly Property SgMgdL As Single
        Get
            Return Me.Sg
        End Get
    End Property

    <DisplayName("Sensor Glucose (mmol/L)")>
    <Column(Order:=5, TypeName:=NameOf([Single]))>
    Public ReadOnly Property SgMmolL As Single
        Get
            If Me.Sg.IsSgInvalid Then Return 0
            Return (Me.Sg / MmolLUnitsDivisor).RoundSg()
        End Get
    End Property

    <DisplayName("Timestamp")>
    <Column(Order:=6, TypeName:="String")>
    <JsonPropertyName("timestamp")>
    Public Property TimestampAsString As String

    <DisplayName("Sensor State")>
    <Column(Order:=7, TypeName:=NameOf([String]))>
    <JsonPropertyName("sensorState")>
    Public Property SensorState As String

    <DisplayName("")>
    <Column(Order:=8, TypeName:=NameOf([String]))>
    Public Property Filler As String

    ''' <summary>
    '''  Returns the sensor glucose value as a string formatted
    '''  according to the current culture and unit preference (mg/dL or mmol/L).
    ''' </summary>
    ''' <returns>A string representation of the sensor glucose value in native units.</returns>
    ''' </summary>
    ''' <returns></returns>
    Public Function ToNativeString() As String
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Dim format As String = GetSgFormat(NativeMmolL)
        Return If(NativeMmolL,
                  Me.SgMmolL.ToString(format, provider),
                  Me.SgMgdL.ToString(format, provider))
    End Function

End Class
