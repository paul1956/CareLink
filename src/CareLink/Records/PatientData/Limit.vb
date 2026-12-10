' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.ComponentModel.DataAnnotations.Schema
Imports System.Text.Json.Serialization

Public Class Limit

    <DisplayName("Index")>
    <Column(Order:=0, TypeName:="RecordNumber")>
    Public Property Index As Integer

    <DisplayName("High Limit")>
    <Column(Order:=1, TypeName:=NameOf([Single]))>
    <JsonPropertyName("highLimit")>
    Public Property HighLimit As Single

    <DisplayName("Timestamp As Date")>
    <Column(Order:=2, TypeName:="Date")>
    <JsonPropertyName("timestampAsDate")>
    Public ReadOnly Property Timestamp As Date
        Get
            Return Me.TimestampAsString.TryParseDateStr()
        End Get
    End Property

    <DisplayName("Timestamp From Pump")>
    <Column(Order:=3, TypeName:="String")>
    <JsonPropertyName("timestamp")>
    Public Property TimestampAsString As String

    <DisplayName("Low Limit")>
    <Column(Order:=4, TypeName:=NameOf([Single]))>
    <JsonPropertyName("lowLimit")>
    Public Property LowLimit As Single

    <DisplayName("Is Low Day Night Enabled")>
    <Column(Order:=5, TypeName:=NameOf([Boolean]))>
    Public Property isLowDayNightEnabled As Boolean

    <DisplayName("Low Day Starts At")>
    <JsonPropertyName("lowDayStartsAt")>
    <Column(Order:=6, TypeName:=NameOf([Int]))>
    Public Property LowDayStartsAt As Integer

    <DisplayName("Low Night Starts At")>
    <JsonPropertyName("lowNightStartsAt")>
    <Column(Order:=7, TypeName:=NameOf([Int]))>
    Public Property LowNightStartsAt As Integer

    <DisplayName("Night Low Limit")>
    <Column(Order:=8, TypeName:=NameOf([Single]))>
    <JsonPropertyName("nightLowLimit")>
    Public Property NightLowLimit As Single

    <DisplayName("Is High Day Night Enabled")>
    <Column(Order:=9, TypeName:=NameOf([Boolean]))>
    Public Property isHighDayNightEnabled As Boolean

    <DisplayName("High Day Starts At")>
    <JsonPropertyName("highDayStartsAt")>
    <Column(Order:=10, TypeName:=NameOf([Int]))>
    Public Property HighDayStartsAt As Integer

    <DisplayName("High Night Starts At")>
    <JsonPropertyName("highNightStartsAt")>
    <Column(Order:=11, TypeName:=NameOf([Int]))>
    Public Property HighNightStartsAt As Integer

    <DisplayName("Night High Limit")>
    <Column(Order:=12, TypeName:=NameOf([Single]))>
    <JsonPropertyName("nightHighLimit")>
    Public Property NightHighLimit As Single

    <DisplayName("Kind")>
    <Column(Order:=13, TypeName:=NameOf([String]))>
    <JsonPropertyName("kind")>
    Public Property Kind As String

    <DisplayName("Version")>
    <Column(Order:=14, TypeName:=NameOf([Int32]))>
    <JsonPropertyName("version")>
    Public Property Version As Integer

    <DisplayName("")>
    <Column(Order:=15, TypeName:=NameOf([String]))>
    Public Property Filler As String

End Class
