' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Text.Json
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class PatientDataFingerprintTests

    <Fact>
    Public Sub NodeHashes_TrackTheirOwnCamelCaseProperties()
        Dim baseline As JsonElement = ParseJsonElement(json:="{""sgs"":[1],""notificationHistory"":[1]}")
        Dim changedSgs As JsonElement = ParseJsonElement(json:="{""sgs"":[2],""notificationHistory"":[1]}")
        Dim changedNotifications As JsonElement = ParseJsonElement(json:="{""sgs"":[1],""notificationHistory"":[2]}")
        Dim missing As JsonElement = ParseJsonElement(json:="{}")

        ComputeSgHash(json:=baseline).Should().NotBeNullOrEmpty()
        ComputeSgHash(json:=baseline).Should().NotBe(unexpected:=ComputeSgHash(json:=changedSgs))
        ComputeSgHash(json:=baseline).Should().Be(expected:=ComputeSgHash(json:=changedNotifications))
        ComputeNotificationHash(json:=baseline).Should().NotBeNullOrEmpty()
        ComputeNotificationHash(json:=baseline).Should() _
                                               .NotBe(unexpected:=ComputeNotificationHash(json:=changedNotifications))
        ComputeNotificationHash(json:=baseline).Should().Be(expected:=ComputeNotificationHash(json:=changedSgs))
        ComputeSgHash(json:=missing).Should().BeEmpty()
        ComputeNotificationHash(json:=missing).Should().BeEmpty()
    End Sub

    <Theory>
    <InlineData("activeInsulin")>
    <InlineData("currentServerTime")>
    <InlineData("infusionRemainingDuration")>
    <InlineData("lastConduitDateTime")>
    <InlineData("lastConduitUpdateServerDateTime")>
    <InlineData("lastMedicalDeviceDataUpdateServerTime")>
    <InlineData("lastSensorTime")>
    <InlineData("notificationHistory")>
    <InlineData("pumpBannerState")>
    Public Sub StableHash_IgnoresVolatileRootValues(key As String)
        Dim before As JsonElement = ParseJsonElement(json:=$"{{""{key}"":1,""stable"":1}}")
        Dim after As JsonElement = ParseJsonElement(json:=$"{{""{key}"":2,""stable"":1}}")

        ComputeStableHash(json:=before).Should().Be(expected:=ComputeStableHash(json:=after))
    End Sub

    <Fact>
    Public Sub StableHash_TracksStableAndNestedValues()
        Dim baseline As JsonElement =
                ParseJsonElement(json:="{""nested"":{""currentServerTime"":1},""stable"":1}")
        Dim nestedChanged As JsonElement =
                ParseJsonElement(json:="{""nested"":{""currentServerTime"":2},""stable"":1}")
        Dim stableChanged As JsonElement =
                ParseJsonElement(json:="{""nested"":{""currentServerTime"":1},""stable"":2}")

        ComputeStableHash(json:=baseline).Should().NotBe(unexpected:=ComputeStableHash(json:=nestedChanged))
        ComputeStableHash(json:=baseline).Should().NotBe(unexpected:=ComputeStableHash(json:=stableChanged))
    End Sub

End Class
