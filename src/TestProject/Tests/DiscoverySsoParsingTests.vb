' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

Public Class DiscoverySsoParsingTests

    <Fact>
    Public Sub ParseDiscoveryJson_Populates_CPEntry()
        Dim discoveryJsonPath As String =
            Path.Combine(AppContext.BaseDirectory, "TestData", "discovery.json")
        Dim json As String = File.ReadAllText(path:=discoveryJsonPath)

        Dim discovery As DiscoveryRoot = Nothing
        Dim parsed As Boolean
        Try
            discovery = json.FromJson(Of DiscoveryRoot)()
            parsed = discovery IsNot Nothing AndAlso
                     discovery.CP IsNot Nothing AndAlso
                     discovery.CP.Count = 1
        Catch ex As Exception
            parsed = False
        End Try

        parsed.Should().BeTrue()
        discovery.CP(index:=0).Region.Should().Be(expected:="US")
        discovery.CP(index:=0).SSOConfiguration.Should().Be(expected:="https://example.com/sso.json")
        discovery.CP(index:=0).UseSSOConfiguration.Should().Be(expected:="SSOConfiguration")
    End Sub

    <Fact>
    Public Sub ParseSsoJson_Populates_Server()
        Dim ssoJsonPath As String = Path.Combine(AppContext.BaseDirectory, "TestData", "sso.json")
        Dim ssoJson As String = File.ReadAllText(path:=ssoJsonPath)

        Dim ssoConfig As SsoConfig = Nothing
        Dim parsed As Boolean
        Try
            ssoConfig = ssoJson.FromJson(Of SsoConfig)()
            parsed = ssoConfig IsNot Nothing
        Catch ex As Exception
            parsed = False
        End Try

        parsed.Should().BeTrue()
        ssoConfig.Server.Hostname.Should().Be(expected:="sso.example.com")
        ssoConfig.Server.Port.Should().Be(expected:=443)
        ssoConfig.Server.Prefix.Should().Be(expected:="auth")
        ssoConfig.Client.ClientId.Should().Be(expected:="test-client")
        ' Keep validating client_secret parsing from SSO config (not token files).
        ssoConfig.Client.ClientSecret.Should().Be(expected:="test-secret")
    End Sub

End Class
