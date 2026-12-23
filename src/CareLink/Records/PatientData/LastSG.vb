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

    <DisplayName("Timestamp")>
    <Column(Order:=4, TypeName:="String")>
    <JsonPropertyName("timestamp")>
    Public Property TimestampAsString As String

    <DisplayName("Sensor State")>
    <Column(Order:=5, TypeName:=NameOf([String]))>
    <JsonPropertyName("sensorState")>
    Public Property SensorState As String

    <DisplayName("")>
    <Column(Order:=6, TypeName:=NameOf([String]))>
    Public Property Filler As String

    ''' <summary>
    '''  Returns the sensor glucose value as a string formatted
    '''  according to the current culture and unit preference (mg/dL or mmol/L).
    ''' </summary>
    ''' <param name="NativeMmolL">
    '''  Indicates whether to format the value in mmol/L (True) or mg/dL (False).
    ''' </param>
    ''' <returns>A string representation of the sensor glucose value in native units.</returns>
    ''' </summary>
    ''' <returns></returns>
    Public Overrides Function ToString() As String
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Dim format As String = GetSgFormat(NativeMmolL)
        Return If(NativeMmolL,
                  (Me.Sg / MmolLUnitsDivisor).ToString(format, provider),
                  Me.Sg.ToString(format, provider))
    End Function

End Class
