# ShowQL

A browser-based visual SQL & database schema designer built with **Blazor WebAssembly (.NET 10)** and **Tailwind CSS v4**.

## Features
- Interactive Node Canvas with C#-calculated SVG relationship lines (`1:1`, `1:N`, `N:M`)
- Inline Column & Constraint Editor
- Multi-Dialect DDL Compiler (PostgreSQL, SQL Server, MySQL, SQLite)
- Schema Diff & Incremental Migration Generator
- Zero-Backend Shareable URL Compression (`BrotliStream` + Base64Url)

## Local Development
```bash
cd src/ShowQL.Client
npm install
cd ../..
dotnet run --project src/ShowQL.Client