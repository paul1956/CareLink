' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class SgExtensionsTests
    Implements IDisposable

    Private ReadOnly _units As New TestNativeUnitsScope()

    Public Sub Dispose() Implements IDisposable.Dispose
        GC.SuppressFinalize(obj:=Me)
        _units.Dispose()
    End Sub

    <Fact>
    Public Sub ScaleSg_KeyValuePair_With_Null_JsonElement_ReturnsEmptyString()
        ' Arrange
        Dim element As JsonElement = JsonElement.Parse(json:="null")
        Dim kvp As New KeyValuePair(Of String, JsonElement)(key:="sg", value:=element)

        ' Act
        Dim actual As String = kvp.ScaleSg()

        ' Assert
        actual.Should().Be(expected:=String.Empty)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub ScaleSg_KeyValuePair_With_Number_JsonElement_ReturnsFormatted()
        ' Arrange
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        Dim element As JsonElement = JsonElement.Parse(json:="100")
        Dim kvp As New KeyValuePair(Of String, JsonElement)(key:="sg", value:=element)
        Dim expected As String = 100.0F.ToString(provider:=CultureInfo.CurrentUICulture)

        ' Act
        Dim actual As String = kvp.ScaleSg()

        ' Assert
        actual.Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub ScaleSg_Single_Mgdl_ReturnsFormattedString()
        ' Arrange
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        Dim value As Single = 100.0F
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Dim expected As String = value.ToString(provider)

        ' Act
        Dim actual As String = value.ScaleSgStr()

        ' Assert
        actual.Should().Be(expected)
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub ScaleSg_Single_MmolL_ReturnsScaledAndRoundedString()
        ' Arrange
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        Dim value As Single = 100.0F
        Dim scaled As Single =
            (value / MmolLUnitsDivisor).RoundSg()
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Dim expected As String = scaled.ToString(provider)

        ' Act
        Dim actual As String = value.ScaleSgStr()

        ' Assert
        actual.Should().Be(expected)

        ' Cleanup
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub ScaleSg_String_DelegatesToParseSingle_And_Scale()
        ' Arrange
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        Dim input As String = "100"
        Dim parsed As Single = input.ParseSingle()
        Dim scaled As Single = (parsed / MmolLUnitsDivisor).RoundSg()
        Dim expected As String = scaled.ToString(provider:=CultureInfo.CurrentUICulture)

        ' Act
        Dim actual As String = input.ScaleSg()

        ' Assert
        actual.Should().Be(expected)

        ' Cleanup
        RestoreDefaults()
    End Sub

End Class
