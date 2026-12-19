import { dotnet } from './_framework/dotnet.js';

const { getAssemblyExports, getConfig, runMain } = await dotnet.create();
globalThis.probeExports = await getAssemblyExports(getConfig().mainAssemblyName);
await runMain();
