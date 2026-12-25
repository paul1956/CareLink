' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class ActiveInsulinTests

    <Fact>
    Public Sub MissingPatientOrInsulinHasNoValidAmount()
        Dim patient As PatientDataInfo = Nothing
        Dim isValid As Boolean = If(patient?.ActiveInsulin?.HasValidAmount(), False)
        isValid.Should().BeFalse()

        patient = New PatientDataInfo()
        isValid = If(patient?.ActiveInsulin?.HasValidAmount(), False)
        isValid.Should().BeFalse()
    End Sub

    <Theory>
    <InlineData(-1.0F, False)>
    <InlineData(-0.001F, True)>
    <InlineData(0.0F, True)>
    <InlineData(1.0F, True)>
    Public Sub ValidAmountUsesRoundedValue(amount As Single, expected As Boolean)
        Dim insulin As New ActiveInsulin With {
            .Amount = amount}

        insulin.HasValidAmount().Should().Be(expected)
    End Sub

    <Fact>
    Public Sub NonFiniteAmountIsInvalid()
        Dim insulin As New ActiveInsulin With {
            .Amount = Single.NaN}
        insulin.HasValidAmount().Should().BeFalse()

        insulin.Amount = Single.PositiveInfinity
        insulin.HasValidAmount().Should().BeFalse()
    End Sub

    <Theory>
    <InlineData(Nothing)>
    <InlineData("")>
    Public Sub MissingTimestampIsInitializedOnce(value As String)
        Dim insulin As New ActiveInsulin With {
            .DateTimeAsString = value}
        Dim before As Date = Date.Now.AddSeconds(value:=-1)

        insulin.EnsureDateTimeAsString()

        Dim timestamp As String = insulin.DateTimeAsString
        Dim parsed As Date
        Date.TryParse(s:=timestamp, result:=parsed).Should().BeTrue()
        parsed.Should().BeOnOrAfter(expected:=before)
        parsed.Should().BeOnOrBefore(expected:=Date.Now)
        insulin.EnsureDateTimeAsString()
        insulin.DateTimeAsString.Should().Be(expected:=timestamp)
    End Sub

    <Theory>
    <InlineData("2026-01-02T03:04:05")>
    <InlineData("  ")>
    Public Sub ExistingTimestampIsPreserved(value As String)
        Dim insulin As New ActiveInsulin With {
            .DateTimeAsString = value}

        insulin.EnsureDateTimeAsString()

        insulin.DateTimeAsString.Should().Be(expected:=value)
    End Sub

End Class
