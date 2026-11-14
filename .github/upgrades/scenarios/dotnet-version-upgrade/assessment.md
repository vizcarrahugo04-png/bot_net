# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v9.0.

## Table of Contents

- [Executive Summary](#executive-Summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
  - [Binding Redirect Configuration](#binding-redirect-configuration)
- [Aggregate NuGet packages details](#aggregate-nuget-packages-details)
- [Top API Migration Challenges](#top-api-migration-challenges)
  - [Technologies and Features](#technologies-and-features)
  - [Most Frequent API Issues](#most-frequent-api-issues)
- [Projects Relationship Graph](#projects-relationship-graph)
- [Project Details](#project-details)

  - [bot_net.csproj](#bot_netcsproj)


## Executive Summary

### Highlevel Metrics

| Metric | Count | Status |
| :--- | :---: | :--- |
| Total Projects | 1 | 0 require upgrade |
| Total NuGet Packages | 36 | All compatible |
| Total Code Files | 21 |  |
| Total Code Files with Incidents | 0 |  |
| Total Lines of Code | 1151 |  |
| Total Number of Issues | 0 |  |
| Estimated LOC to modify | 0+ | at least 0.0% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Package Issues | API Issues | Binding Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| [bot_net.csproj](#bot_netcsproj) | net10.0 | ✅ None | 0 | 0 | 0 |  | AspNetCore, Sdk Style = True |

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 36 | 100.0% |
| ⚠️ Incompatible | 0 | 0.0% |
| 🔄 Upgrade Recommended | 0 | 0.0% |
| ***Total NuGet Packages*** | ***36*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 0 |  |
| ***Total APIs Analyzed*** | ***0*** |  |

## Aggregate NuGet packages details

| Package | Current Version | Suggested Version | Projects | Description |
| :--- | :---: | :---: | :--- | :--- |
| AngleSharp | 1.10.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Azure.Core | 1.47.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Azure.Identity | 1.14.2 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Google.Apis | 1.72.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Google.Apis.Auth | 1.72.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Google.Apis.Auth.AspNetCore3 | 1.70.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Google.Apis.Core | 1.72.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Google.Apis.Gmail.v1 | 1.72.0.3966 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.AspNetCore.Authentication.OpenIdConnect | 3.0.3 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Bcl.AsyncInterfaces | 8.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Bcl.Cryptography | 9.0.4 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Data.SqlClient | 6.1.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Data.SqlClient.SNI.runtime | 6.0.2 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.EntityFrameworkCore | 10.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.EntityFrameworkCore.Abstractions | 10.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.EntityFrameworkCore.Analyzers | 10.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.EntityFrameworkCore.Relational | 10.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.EntityFrameworkCore.SqlServer | 10.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Identity.Client | 4.73.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.Identity.Client.Extensions.Msal | 4.73.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.Abstractions | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.JsonWebTokens | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.Logging | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.Protocols | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.Protocols.OpenIdConnect | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.IdentityModel.Tokens | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Microsoft.SqlServer.Server | 1.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| Newtonsoft.Json | 13.0.4 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.ClientModel | 1.5.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.CodeDom | 7.0.0 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.Configuration.ConfigurationManager | 9.0.4 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.IdentityModel.Tokens.Jwt | 7.7.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.Management | 7.0.2 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.Memory.Data | 8.0.1 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.Security.Cryptography.Pkcs | 9.0.4 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |
| System.Security.Cryptography.ProtectedData | 9.0.4 |  | [bot_net.csproj](#bot_netcsproj) | ✅Compatible |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |

## Projects Relationship Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart LR
    P1["<b>📦&nbsp;bot_net.csproj</b><br/><small>net10.0</small>"]
    click P1 "#bot_netcsproj"

```

## Project Details

<a id="bot_netcsproj"></a>
### bot_net.csproj

#### Project Info

- **Current Target Framework:** net10.0✅
- **SDK-style**: True
- **Project Kind:** AspNetCore
- **Dependencies**: 0
- **Dependants**: 0
- **Number of Files**: 28
- **Lines of Code**: 1151
- **Estimated LOC to modify**: 0+ (at least 0.0% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["bot_net.csproj"]
        MAIN["<b>📦&nbsp;bot_net.csproj</b><br/><small>net10.0</small>"]
        click MAIN "#bot_netcsproj"
    end

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 0 |  |
| ***Total APIs Analyzed*** | ***0*** |  |

