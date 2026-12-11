#!/usr/bin/env node
/**
 * Windows-only MCP binary launcher for senstar-oss/MSBuildStructuredLog (binlog-mcp).
 *
 * Downloads the compiled BinlogMcpServer binary zip on first run via `gh release download`
 * into `${PLUGIN_DATA}/<version>/<rid>/` and spawns it with inherited stdio.
 *
 * IMPORTANT: Never write to stdout — stdout is reserved for MCP JSON-RPC frames.
 */

import { spawn, spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

const CONFIG = {
  repo: "senstar-oss/MSBuildStructuredLog",
  tagPrefix: "v",
  supportedPlatforms: ["win32"],
  assetName: (rid, version) => `binlog-mcp-bin-${version}-${rid}.zip`,
  binaryPath: () => "BinlogMcpServer.exe",
};

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const RID_MAP = {
  "win32:x64": "win-x64",
  "win32:arm64": "win-x64",
};

function fail(message) {
  console.error(`[binlog-mcp] ERROR: ${message}`);
  process.exit(1);
}

function log(message) {
  console.error(`[binlog-mcp] ${message}`);
}

function resolveVersion(pluginRoot) {
  if (process.env.PLUGIN_VERSION) {
    return process.env.PLUGIN_VERSION.replace(/^v/, "");
  }
  const manifestPath = path.join(pluginRoot, "plugin.json");
  if (!fs.existsSync(manifestPath)) {
    fail(`plugin.json not found at ${manifestPath} and PLUGIN_VERSION is not set.`);
  }
  const manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
  if (!manifest.version) {
    fail(`plugin.json at ${manifestPath} is missing a "version" field.`);
  }
  return String(manifest.version).replace(/^v/, "");
}

function runQuiet(command, args) {
  return spawnSync(command, args, {
    stdio: ["ignore", "pipe", "pipe"],
    encoding: "utf8",
  });
}

function extractZip(archivePath, destDir) {
  let res = runQuiet("tar", ["-xf", archivePath, "-C", destDir]);
  if (res.status !== 0) {
    res = runQuiet("powershell.exe", [
      "-NoProfile",
      "-NonInteractive",
      "-Command",
      `Expand-Archive -LiteralPath '${archivePath.replace(/'/g, "''")}' -DestinationPath '${destDir.replace(/'/g, "''")}' -Force`,
    ]);
  }
  if (res.status !== 0) {
    fail(`Failed to extract ${archivePath}: ${res.stderr || res.error?.message}`);
  }
}

function ensureBinary(cacheDir, version, rid) {
  const relBinary = CONFIG.binaryPath();
  const finalBinary = path.join(cacheDir, relBinary);

  if (fs.existsSync(finalBinary)) {
    return finalBinary;
  }

  const tag = `${CONFIG.tagPrefix}${version}`;
  const asset = CONFIG.assetName(rid, version);

  fs.mkdirSync(path.dirname(cacheDir), { recursive: true });
  const stageDir = `${cacheDir}.tmp-${process.pid}-${Date.now()}`;
  const downloadDir = path.join(stageDir, "_download");
  const extractDir = path.join(stageDir, "_extract");
  fs.mkdirSync(downloadDir, { recursive: true });
  fs.mkdirSync(extractDir, { recursive: true });

  try {
    log(`Downloading ${asset} from ${CONFIG.repo}@${tag}...`);
    const dl = runQuiet("gh", [
      "release",
      "download",
      tag,
      "--repo",
      CONFIG.repo,
      "--pattern",
      asset,
      "--dir",
      downloadDir,
    ]);

    if (dl.error?.code === "ENOENT") {
      fail("GitHub CLI ('gh') is required on PATH to download binlog-mcp binaries.");
    }
    if (dl.status !== 0) {
      fail(
        `gh release download failed for ${CONFIG.repo}@${tag} (${asset}). ` +
          `Ensure 'gh' is authenticated ('gh auth status'). Details:\n${dl.stderr}`
      );
    }

    const downloadedPath = path.join(downloadDir, asset);
    if (!fs.existsSync(downloadedPath)) {
      fail(`Expected downloaded asset at ${downloadedPath}, but it was not found.`);
    }

    extractZip(downloadedPath, extractDir);

    const stagedBinary = path.join(extractDir, relBinary);
    if (!fs.existsSync(stagedBinary)) {
      fail(`Extracted archive did not contain expected binary '${relBinary}'.`);
    }

    try {
      fs.renameSync(extractDir, cacheDir);
    } catch (err) {
      if (!fs.existsSync(finalBinary)) {
        throw err;
      }
    }
  } finally {
    fs.rmSync(stageDir, { recursive: true, force: true });
  }

  return finalBinary;
}

function main() {
  if (!CONFIG.supportedPlatforms.includes(process.platform)) {
    fail(
      `binlog-mcp is Windows-only (supported: ${CONFIG.supportedPlatforms.join(", ")}, ` +
        `current: ${process.platform}).`
    );
  }

  const rid = RID_MAP[`${process.platform}:${process.arch}`];
  if (!rid) {
    fail(`Unsupported Windows architecture: ${process.arch}.`);
  }

  const pluginRoot = process.env.PLUGIN_ROOT || __dirname;
  const version = resolveVersion(pluginRoot);
  const pluginData =
    process.env.PLUGIN_DATA ||
    path.join(os.homedir(), ".cache", "senstar-copilot-plugins", "binlog-mcp");

  const cacheDir = path.join(pluginData, version, rid);
  const binary = ensureBinary(cacheDir, version, rid);

  const child = spawn(binary, process.argv.slice(2), {
    stdio: "inherit",
    env: process.env,
  });

  const forwardSignal = (sig) => {
    if (!child.killed) {
      child.kill(sig);
    }
  };
  process.on("SIGINT", () => forwardSignal("SIGINT"));
  process.on("SIGTERM", () => forwardSignal("SIGTERM"));

  child.on("error", (err) => {
    fail(`Failed to start ${binary}: ${err.message}`);
  });

  child.on("exit", (code, signal) => {
    if (signal) {
      process.kill(process.pid, signal);
    } else {
      process.exit(code ?? 0);
    }
  });
}

main();
