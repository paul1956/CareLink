' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Threading
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class NativeMmolLSupportTests
    Implements IDisposable

    Private ReadOnly _units As New TestNativeUnitsScope()

    Public Sub Dispose() Implements IDisposable.Dispose
        GC.SuppressFinalize(obj:=Me)
        _units.Dispose()
    End Sub

    <Fact>
    Public Sub GetBgUnits_ReturnsCorrectUnits()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        BgUnits.Should().Be(expected:="Mmol/l")
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        BgUnits.Should().Be(expected:="mg/dL")
    End Sub

    <Fact>
    Public Sub GetPrecisionDigits_ReturnsCorrectDigits()
        TestNativeUnitsScope.SetUnits(asMmolL:=True)
        GetPrecisionDigits().Should().Be(expected:=2)
        TestNativeUnitsScope.SetUnits(asMmolL:=False)
        GetPrecisionDigits().Should().Be(expected:=0)
    End Sub

    <Fact>
    Public Sub GetSgFormat_UsesCurrentUICultureDecimalSeparator()
        Dim oldUi As CultureInfo = CultureInfo.CurrentUICulture
        Try
            ' Use a culture with a different decimal separator (comma)
            Dim testUi As New CultureInfo("fr-FR")
            Thread.CurrentThread.CurrentUICulture = testUi

            GetSgFormat(nativeMmolL:=True, withSign:=False).Should().Be(expected:="0.0")
            GetSgFormat(nativeMmolL:=True, withSign:=True).Should().Be(expected:="+0.0;-0.0;0.0")

            GetSgFormat(nativeMmolL:=False, withSign:=False).Should().Be(expected:="0")
            GetSgFormat(nativeMmolL:=False, withSign:=True).Should().Be(expected:="+0;-0;0")
        Finally
            Thread.CurrentThread.CurrentUICulture = oldUi
            RestoreDefaults()
        End Try
    End Sub

    <Fact>
    Public Sub GetSgFormat_WithoutSign_ReturnsCorrectFormat()
        GetSgFormat(nativeMmolL:=True).Should().Be(expected:="0.0")
        GetSgFormat(nativeMmolL:=False).Should().Be(expected:="0")
    End Sub

    <Fact>
    Public Sub GetSgFormat_WithoutSign_ReturnsCorrectFormat_WithCulture()
        GetSgFormat(nativeMmolL:=True, withSign:=False).Should().Be(expected:="0.0")
        GetSgFormat(nativeMmolL:=False, withSign:=False).Should().Be(expected:="0")
        RestoreDefaults()
    End Sub

    <Fact>
    Public Sub GetSgFormat_WithSign_ReturnsCorrectFormat()
        GetSgFormat(nativeMmolL:=True, withSign:=True).Should().Be(expected:="+0.0;-0.0;0.0")
        GetSgFormat(nativeMmolL:=False, withSign:=True).Should().Be(expected:="+0;-0;0")
    End Sub

    <Fact>
    Public Sub NativeMmolL_ChangesImmediatelyWithPatientOrUnits()
        Dim first As New PatientDataInfo With {.BgUnits = "MMOLL"}
        Dim second As New PatientDataInfo With {.BgUnits = "MGDL"}
        Dim reading As New LastSG With {.Sg = 180.0F}
        PatientData = first
        NativeMmolL.Should().BeTrue()
        reading.SgMgdL.ToNativeSgString().Should().Be(
            expected:=10.0F.ToString(format:="0.0",
                                     provider:=CultureInfo.CurrentUICulture))

        PatientData = second
        NativeMmolL.Should().BeFalse()
        reading.SgMgdL.ToNativeSgString().Should().Be(expected:="180")
        second.BgUnits = "MMOL_L"
        NativeMmolL.Should().BeTrue()
        PatientData = first
        first.BgUnits = "MG_DL"
        NativeMmolL.Should().BeFalse()
    End Sub

    <Theory>
    <InlineData(Nothing)>
    <InlineData("")>
    <InlineData("unknown")>
    Public Sub NativeMmolL_RejectsMissingOrUnknownUnits(units As String)
        PatientData.BgUnits = units
        Dim act As Action = Sub()
                                Dim value As Boolean = NativeMmolL
                            End Sub

        act.Should().Throw(Of InvalidOperationException)().WithMessage(expectedWildcardPattern:="*glucose units*")
    End Sub

    <Fact>
    Public Sub NativeMmolL_RejectsMissingPatient()
        PatientData = Nothing
        Dim act As Action = Sub()
                                Dim value As Boolean = NativeMmolL
                            End Sub

        act.Should().Throw(Of InvalidOperationException)().WithMessage(expectedWildcardPattern:="*Patient data*unavailable*")
        GetTirHighLimit(asMmolL:=True).Should().Be(expected:=10.0F)
        GetTirLowLimit(asMmolL:=False).Should().Be(expected:=70.0F)
    End Sub

    <Theory>
    <InlineData("MGDL", False)>
    <InlineData("MG_DL", False)>
    <InlineData("mg/dL", False)>
    <InlineData("MMOLL", True)>
    <InlineData("MMOL_L", True)>
    <InlineData(" mmol/l ", True)>
    Public Sub NativeMmolL_UsesUnitsFromDeserializedPatient(units As String, expected As Boolean)
        Dim json As String = $"{{""bgUnits"":""{units}""}}"
        PatientData = json.FromJson(Of PatientDataInfo)()

        NativeMmolL.Should().Be(expected)
        PatientData.BgUnits.Should().Be(expected:=units)
    End Sub

    <Theory>
    <InlineData(False, "en-US", "0", "-18")>
    <InlineData(True, "en-US", "0.0", "-1.0")>
    <InlineData(True, "fr-FR", "0,0", "-1,0")>
    Public Sub ToNativeSgString_FormatsInvalidValuesWithoutTreatingThemAsValidReadings(
        asMmolL As Boolean,
        cultureName As String,
        expectedZero As String,
        expectedNegative As String)

        Dim previousUiCulture As CultureInfo = CultureInfo.CurrentUICulture
        Try
            TestNativeUnitsScope.SetUnits(asMmolL)
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(name:=cultureName)
            Dim zero As Single = 0
            Dim negative As Single = -18
            zero.ToNativeSgString().Should().Be(expected:=expectedZero)
            negative.ToNativeSgString().Should().Be(expected:=expectedNegative)
            Single.NaN.ToNativeSgString().Should().Be(expected:=CultureInfo.CurrentUICulture.NumberFormat.NaNSymbol)
        Finally
            Thread.CurrentThread.CurrentUICulture = previousUiCulture
        End Try
    End Sub

End Class
