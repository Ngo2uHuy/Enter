// H1-03/04/05: chỉ compile mẫu hợp lệ/vi phạm; không load hay chạy code ERP.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { ROOT } from './lib.mjs';

const analyzer = path.join(ROOT, 'src/backend/Erp.Analyzers/bin/Release/netstandard2.0/Erp.Analyzers.dll');
if (!fs.existsSync(analyzer)) {
  console.error('Build solution Release trước khi kiểm analyzer.');
  process.exit(1);
}
const xml = (value) => value.replaceAll('&', '&amp;').replaceAll('"', '&quot;').replaceAll('<', '&lt;');
const versions = fs.readFileSync(path.join(ROOT, 'Directory.Packages.props'), 'utf8');
const provider = /Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="([^"]+)"/.exec(versions)?.[1];
if (!provider) throw new Error('Không tìm thấy version EF provider đã pin.');
const cases = [
  {
    name: 'valid-core', assembly: 'Erp.Core', expected: [], references: '',
    source: 'namespace Erp.Core.Modules.Finance.Contracts { public record Amount(decimal Value); } namespace Erp.Core.Modules.Sales.Application { public class Valid { public decimal TotalAmount { get; set; } public Erp.Core.Modules.Finance.Contracts.Amount Read() => new(TotalAmount); } }',
  },
  {
    name: 'forbidden-operations', assembly: 'Erp.Harness', expected: ['ERP0001', 'ERP0002', 'ERP0003', 'ERP0004', 'ERP0006'],
    references: `<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="${xml(provider)}" />`,
    source: `using System; using System.Linq; using Microsoft.EntityFrameworkCore;
namespace Erp.Core.Modules.Finance.Domain { public class InternalJournal { } }
namespace Erp.Core.Modules.Sales.Application {
  public class Violations {
    public double TotalAmount { get; set; }
    public decimal Round(decimal value) => Math.Round(value, 2);
    public IQueryable<Violations> Query(IQueryable<Violations> query) => query.IgnoreQueryFilters();
    public int Write(DbContext db, string sql) => db.Database.ExecuteSqlRaw(sql);
    public object Internal() => new Erp.Core.Modules.Finance.Domain.InternalJournal();
  }
}`,
  },
  {
    name: 'forbidden-layer', assembly: 'Erp.Core', expected: ['ERP0005'],
    references: '<FrameworkReference Include="Microsoft.AspNetCore.App" />',
    source: 'namespace Erp.Core { public class InvalidLayer { public Microsoft.AspNetCore.Http.HttpContext? Context { get; set; } } }',
  },
  {
    name: 'forbidden-project-reference', assembly: 'Erp.BuildingBlocks', expected: ['ERP0005'],
    references: `<Reference Include="Erp.Core"><HintPath>${xml(path.join(ROOT, 'src/backend/Erp.Core/bin/Release/net10.0/Erp.Core.dll'))}</HintPath></Reference>`,
    source: 'namespace Erp.BuildingBlocks { public class InvalidDependency { } }',
  },
];
const temporary = fs.mkdtempSync(path.join(os.tmpdir(), 'enter-analyzer-static-'));
const output = path.join(ROOT, 'tools/harness/out/analyzers');
fs.mkdirSync(output, { recursive: true });
const results = [];
try {
  for (const item of cases) {
    const dir = path.join(temporary, item.name);
    fs.mkdirSync(dir);
    fs.writeFileSync(path.join(dir, 'Check.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><AssemblyName>${item.assembly}</AssemblyName><Nullable>enable</Nullable><EnableNETAnalyzers>false</EnableNETAnalyzers></PropertyGroup><ItemGroup><Analyzer Include="${xml(analyzer)}" />${item.references}</ItemGroup></Project>`);
    fs.writeFileSync(path.join(dir, 'Source.cs'), item.source);
    const run = spawnSync('dotnet', ['build', path.join(dir, 'Check.csproj'), '-c', 'Release', '--nologo', '-v', 'minimal'], { cwd: ROOT, encoding: 'utf8', timeout: 120_000 });
    const log = `${run.stdout ?? ''}\n${run.stderr ?? ''}\n${run.error?.message ?? ''}`;
    fs.writeFileSync(path.join(output, `${item.name}.log`), log);
    const diagnostics = [...new Set([...log.matchAll(/\berror (\w+):/g)].map((m) => m[1]))].sort();
    const passed = run.status === (item.expected.length ? 1 : 0) && JSON.stringify(diagnostics) === JSON.stringify(item.expected);
    results.push({ name: item.name, exit_code: run.status, expected: item.expected, diagnostics, passed });
    console.log(`${passed ? 'PASS' : 'FAIL'} ${item.name}: exit=${run.status}, diagnostics=${diagnostics.join(',') || 'none'}`);
  }
} finally {
  fs.rmSync(temporary, { recursive: true, force: true });
}
fs.writeFileSync(path.join(output, 'results.json'), JSON.stringify({ static_compilation_only: true, product_runtime_executed: false, results }, null, 2));
if (results.some((item) => !item.passed)) process.exitCode = 1;
