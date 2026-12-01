const vscode = require('vscode');
const fs = require('fs');
const path = require('path');
const { spawn } = require('child_process');

const DEFAULT_THEME = {
  _ayuda: 'Modifica cualquier color hexadecimal (#RRGGBB) o fontStyle (\'bold\', \'italic\', \'\') y guarda este archivo para actualizar los colores de TRIA al instante.',
  keywordsControl: { foreground: '#C678DD', fontStyle: 'bold' },
  keywordsDeclaration: { foreground: '#E06C75', fontStyle: 'bold' },
  types: { foreground: '#E5C07B', fontStyle: '' },
  booleans: { foreground: '#D19A66', fontStyle: 'bold' },
  builtins: { foreground: '#56B6C2', fontStyle: 'bold' },
  functions: { foreground: '#61AFEF', fontStyle: '' },
  strings: { foreground: '#98C379', fontStyle: '' },
  interpolation: { foreground: '#E06C75', fontStyle: '' },
  numbers: { foreground: '#D19A66', fontStyle: '' },
  operators: { foreground: '#56B6C2', fontStyle: '' },
  comments: { foreground: '#7F848E', fontStyle: 'italic' },
  variables: { foreground: '#ABB2BF', fontStyle: '' },
  punctuation: { foreground: '#848B98', fontStyle: '' }
};

const SCOPE_MAP = {
  keywordsControl: ['keyword.control.tria', 'keyword.control.conditional.tria'],
  keywordsDeclaration: ['keyword.declaration.tria'],
  types: ['storage.type.primitive.tria'],
  booleans: ['constant.language.boolean.tria'],
  builtins: ['support.function.builtin.tria'],
  functions: ['entity.name.function.tria'],
  strings: ['string.quoted.double.tria', 'string.quoted.single.tria'],
  interpolation: [
    'variable.other.interpolation.tria',
    'punctuation.section.interpolation.begin.tria',
    'punctuation.section.interpolation.end.tria',
    'constant.character.escape.tria'
  ],
  numbers: ['constant.numeric.tria'],
  operators: [
    'keyword.operator.arrow.tria',
    'keyword.operator.comparison.tria',
    'keyword.operator.logical.tria',
    'keyword.operator.arithmetic.tria',
    'keyword.operator.assignment.tria'
  ],
  comments: [
    'comment.line.double-slash.tria',
    'comment.block.tria',
    'punctuation.definition.comment.begin.tria',
    'punctuation.definition.comment.end.tria'
  ],
  variables: ['variable.other.tria'],
  punctuation: [
    'punctuation.terminator.statement.tria',
    'punctuation.separator.tria',
    'punctuation.brackets.tria'
  ]
};

const ALL_TRIA_SCOPES = new Set(Object.values(SCOPE_MAP).flat());

/**
 * Resuelve la ruta del archivo theme.json activo.
 */
function resolveThemeJsonPath(context) {
  const config = vscode.workspace.getConfiguration('tria');
  const customPath = (config.get('themeJsonPath') || '').trim();
  if (customPath && fs.existsSync(customPath)) {
    return customPath;
  }

  const folders = vscode.workspace.workspaceFolders || [];
  for (const folder of folders) {
    const workspaceTheme = path.join(folder.uri.fsPath, '.vscode', 'tria-theme.json');
    if (fs.existsSync(workspaceTheme)) {
      return workspaceTheme;
    }
  }

  return path.join(context.extensionPath, 'theme.json');
}

/**
 * Convierte una entrada del theme.json (string o { foreground, fontStyle }) a settings de TextMate.
 */
function normalizeRuleSetting(entry) {
  if (typeof entry === 'string') {
    return { foreground: entry };
  }
  if (entry && typeof entry === 'object') {
    const settings = {};
    if (typeof entry.foreground === 'string' && entry.foreground.trim()) {
      settings.foreground = entry.foreground.trim();
    }
    if (typeof entry.fontStyle === 'string') {
      settings.fontStyle = entry.fontStyle.trim();
    }
    return Object.keys(settings).length > 0 ? settings : null;
  }
  return null;
}

/**
 * Lee theme.json y actualiza solo las reglas *.tria en editor.tokenColorCustomizations.
 */
async function syncColorsFromThemeJson(context, showToast = false) {
  const triaConfig = vscode.workspace.getConfiguration('tria');
  if (!triaConfig.get('syncColorsFromThemeJson', true)) {
    return;
  }

  const themePath = resolveThemeJsonPath(context);
  if (!fs.existsSync(themePath)) {
    return;
  }

  let themeData;
  try {
    const raw = fs.readFileSync(themePath, 'utf8');
    themeData = JSON.parse(raw);
  } catch (err) {
    vscode.window.showErrorMessage(`TRIA theme.json inválido: ${err.message}`);
    return;
  }

  const triaRules = [];
  for (const [key, scopes] of Object.entries(SCOPE_MAP)) {
    const settings = normalizeRuleSetting(themeData[key]);
    if (settings) {
      triaRules.push({
        name: `TRIA: ${key}`,
        scope: scopes,
        settings
      });
    }
  }

  const editorConfig = vscode.workspace.getConfiguration('editor');
  const currentCustomizations = editorConfig.get('tokenColorCustomizations');
  const nextCustomizations = currentCustomizations && typeof currentCustomizations === 'object'
    ? JSON.parse(JSON.stringify(currentCustomizations))
    : {};

  const existingRules = Array.isArray(nextCustomizations.textMateRules)
    ? nextCustomizations.textMateRules
    : [];

  const nonTriaRules = existingRules.filter((rule) => {
    if (!rule || !rule.scope) return true;
    const scopes = Array.isArray(rule.scope) ? rule.scope : [rule.scope];
    return !scopes.some((s) => ALL_TRIA_SCOPES.has(s) || (typeof s === 'string' && s.endsWith('.tria')));
  });

  const mergedRules = [...nonTriaRules, ...triaRules];
  if (JSON.stringify(existingRules) === JSON.stringify(mergedRules)) {
    return;
  }

  nextCustomizations.textMateRules = mergedRules;
  await editorConfig.update(
    'tokenColorCustomizations',
    nextCustomizations,
    vscode.ConfigurationTarget.Global
  );

  if (showToast) {
    vscode.window.setStatusBarMessage('TRIA: Colores actualizados desde theme.json', 3000);
  }
}

/**
 * Busca el proyecto C# del intérprete (Lexer.csproj).
 */
function findInterpreterProject(programPath) {
  const config = vscode.workspace.getConfiguration('tria');
  const configured = (config.get('interpreterProjectPath') || '').trim();
  if (configured && fs.existsSync(configured)) {
    return configured;
  }

  // 1. Buscar subiendo desde el directorio del archivo .tr
  if (programPath) {
    let dir = path.dirname(programPath);
    for (let i = 0; i < 6; i++) {
      const candidate = path.join(dir, 'Lexer.csproj');
      if (fs.existsSync(candidate)) {
        return candidate;
      }
      const parent = path.dirname(dir);
      if (parent === dir) break;
      dir = parent;
    }
  }

  // 2. Buscar en los workspace folders abiertos
  const folders = vscode.workspace.workspaceFolders || [];
  for (const folder of folders) {
    const candidate = path.join(folder.uri.fsPath, 'Lexer.csproj');
    if (fs.existsSync(candidate)) {
      return candidate;
    }
  }

  // 3. Fallback por defecto
  const defaultPath = '/home/bryan/Projects/tria-interpreter/Lexer.csproj';
  if (fs.existsSync(defaultPath)) {
    return defaultPath;
  }

  return null;
}

/**
 * Parsea diagnósticos del CLI de TRIA:
 *   error[TRIA-E1001]: unexpected character '@'
 *     --> file.tr:5:28
 * y los refleja en VSCode/VSCodium.
 */
function updateDiagnosticsFromOutput(programPath, outputText, diagnosticCollection) {
  if (!programPath) return;
  const cleanOutput = outputText.replace(/\x1b\[[0-9;]*m/g, '');
  const uri = vscode.Uri.file(programPath);
  const diagnostics = [];
  const regex = /^(error|warning)\[([^\]]+)\]:\s*(.+)\r?\n\s*-->\s*.+?:(\d+):(\d+)/gm;

  let match;
  while ((match = regex.exec(cleanOutput)) !== null) {
    const severity = match[1] === 'warning'
      ? vscode.DiagnosticSeverity.Warning
      : vscode.DiagnosticSeverity.Error;
    const code = match[2];
    const message = match[3].trim();
    const line = Math.max(0, parseInt(match[4], 10) - 1);
    const col = Math.max(0, parseInt(match[5], 10) - 1);

    const range = new vscode.Range(line, col, line, col + 1);
    const diag = new vscode.Diagnostic(range, message, severity);
    diag.code = code;
    diag.source = 'TRIA';
    diagnostics.push(diag);
  }

  diagnosticCollection.set(uri, diagnostics);
}

/**
 * Sesión DAP inline para ejecutar y depurar archivos .tr desde el botón Debug / F5.
 */
class TriaDebugSession {
  constructor(diagnosticCollection) {
    this._diagnosticCollection = diagnosticCollection;
    this._onDidSendMessage = new vscode.EventEmitter();
    this.onDidSendMessage = this._onDidSendMessage.event;
    this._seq = 1;
    this._child = null;
    this._outputBuffer = '';
    this._programPath = '';
  }

  dispose() {
    if (this._child && !this._child.killed) {
      this._child.kill();
    }
    this._onDidSendMessage.dispose();
  }

  sendResponse(request, body = {}) {
    this._onDidSendMessage.fire({
      seq: this._seq++,
      type: 'response',
      request_seq: request.seq,
      success: true,
      command: request.command,
      body
    });
  }

  sendErrorResponse(request, message) {
    this._onDidSendMessage.fire({
      seq: this._seq++,
      type: 'response',
      request_seq: request.seq,
      success: false,
      command: request.command,
      message
    });
  }

  sendEvent(event, body = {}) {
    this._onDidSendMessage.fire({
      seq: this._seq++,
      type: 'event',
      event,
      body
    });
  }

  sendOutput(text, category = 'stdout') {
    this.sendEvent('output', { category, output: text });
  }

  handleMessage(message) {
    if (message.type !== 'request') return;

    switch (message.command) {
      case 'initialize':
        this.sendResponse(message, {
          supportsConfigurationDoneRequest: true,
          supportsTerminateRequest: true
        });
        this.sendEvent('initialized');
        break;

      case 'configurationDone':
        this.sendResponse(message);
        break;

      case 'launch':
        this._handleLaunch(message);
        break;

      case 'evaluate':
        // Permite enviar texto por stdin desde la Debug Console (para read())
        if (this._child && this._child.stdin && !this._child.stdin.destroyed) {
          const input = message.arguments?.expression ?? '';
          this._child.stdin.write(`${input}\n`);
          this.sendResponse(message, { result: `> ${input}`, variablesReference: 0 });
        } else {
          this.sendResponse(message, { result: '', variablesReference: 0 });
        }
        break;

      case 'disconnect':
      case 'terminate':
        if (this._child && !this._child.killed) {
          this._child.kill();
        }
        this.sendResponse(message);
        this.sendEvent('terminated');
        break;

      default:
        this.sendResponse(message);
        break;
    }
  }

  _handleLaunch(request) {
    const args = request.arguments || {};
    const programPath = args.program;
    const mode = args.mode || 'run';
    const consoleMode = args.console || 'internalConsole';
    const projectPath = args.projectPath || findInterpreterProject(programPath);

    if (!programPath || !fs.existsSync(programPath)) {
      this.sendErrorResponse(request, `No se encontró el archivo TRIA: '${programPath || ''}'`);
      this.sendEvent('terminated');
      return;
    }

    if (!projectPath || !fs.existsSync(projectPath)) {
      this.sendErrorResponse(
        request,
        'No se encontró Lexer.csproj. Configura "tria.interpreterProjectPath" en Settings.'
      );
      this.sendEvent('terminated');
      return;
    }

    this._programPath = programPath;
    this._diagnosticCollection.delete(vscode.Uri.file(programPath));

    if (consoleMode === 'integratedTerminal') {
      const terminal = getOrCreateTriaTerminal(path.dirname(projectPath));
      terminal.show(true);
      terminal.sendText(
        `dotnet run --project "${projectPath}" -- ${mode} "${programPath}"`
      );
      this.sendResponse(request);
      this.sendOutput(`Ejecutando '${path.basename(programPath)}' en la terminal integrada...\n`, 'console');
      this.sendEvent('terminated');
      this.sendEvent('exited', { exitCode: 0 });
      return;
    }

    this.sendResponse(request);
    this.sendOutput(`[TRIA Debug] Ejecutando (${mode}): ${programPath}\n`, 'console');

    const child = spawn(
      'dotnet',
      ['run', '--project', projectPath, '--', mode, programPath],
      {
        cwd: path.dirname(projectPath),
        env: { ...process.env }
      }
    );
    this._child = child;

    child.stdout.on('data', (chunk) => {
      const text = chunk.toString();
      this._outputBuffer += text;
      this.sendOutput(text, 'stdout');
    });

    child.stderr.on('data', (chunk) => {
      const text = chunk.toString();
      this._outputBuffer += text;
      this.sendOutput(text, 'stderr');
    });

    child.on('error', (err) => {
      this.sendOutput(`\nError al iniciar dotnet: ${err.message}\n`, 'stderr');
      this.sendEvent('terminated');
      this.sendEvent('exited', { exitCode: 1 });
    });

    child.on('close', (code) => {
      updateDiagnosticsFromOutput(
        this._programPath,
        this._outputBuffer,
        this._diagnosticCollection
      );
      this.sendOutput(`\n[TRIA Debug] Proceso finalizado con código ${code ?? 0}.\n`, 'console');
      this.sendEvent('exited', { exitCode: code ?? 0 });
      this.sendEvent('terminated');
    });
  }
}

let sharedTriaTerminal = null;
function getOrCreateTriaTerminal(cwd) {
  if (sharedTriaTerminal && sharedTriaTerminal.exitStatus === undefined) {
    return sharedTriaTerminal;
  }
  sharedTriaTerminal = vscode.window.createTerminal({
    name: 'TRIA Runner',
    cwd
  });
  return sharedTriaTerminal;
}

async function getTargetTriaFile(resourceUri) {
  let filePath = resourceUri?.fsPath;
  if (!filePath && vscode.window.activeTextEditor) {
    filePath = vscode.window.activeTextEditor.document.uri.fsPath;
  }

  if (!filePath || !filePath.endsWith('.tr')) {
    vscode.window.showWarningMessage('Abre un archivo .tr para ejecutar esta acción.');
    return null;
  }

  const openDoc = vscode.workspace.textDocuments.find((d) => d.uri.fsPath === filePath);
  if (openDoc && openDoc.isDirty) {
    await openDoc.save();
  }

  return filePath;
}

async function runInTerminalMode(mode, resourceUri) {
  const filePath = await getTargetTriaFile(resourceUri);
  if (!filePath) return;

  const projectPath = findInterpreterProject(filePath);
  if (!projectPath) {
    vscode.window.showErrorMessage(
      'No se encontró Lexer.csproj. Configura "tria.interpreterProjectPath" en Settings.'
    );
    return;
  }

  const terminal = getOrCreateTriaTerminal(path.dirname(projectPath));
  terminal.show(true);
  terminal.sendText(`dotnet run --project "${projectPath}" -- ${mode} "${filePath}"`);
}

function activate(context) {
  const diagnosticCollection = vscode.languages.createDiagnosticCollection('tria');
  context.subscriptions.push(diagnosticCollection);

  // 1. Sincronizar colores desde theme.json al activar y cada vez que se edite
  syncColorsFromThemeJson(context, false);

  const saveWatcher = vscode.workspace.onDidSaveTextDocument((doc) => {
    const activeThemePath = resolveThemeJsonPath(context);
    if (path.resolve(doc.uri.fsPath) === path.resolve(activeThemePath)) {
      syncColorsFromThemeJson(context, true);
    }
  });
  context.subscriptions.push(saveWatcher);

  const configWatcher = vscode.workspace.onDidChangeConfiguration((e) => {
    if (
      e.affectsConfiguration('tria.syncColorsFromThemeJson') ||
      e.affectsConfiguration('tria.themeJsonPath')
    ) {
      syncColorsFromThemeJson(context, true);
    }
  });
  context.subscriptions.push(configWatcher);

  // 2. Proveedor y Factory para el botón Debug / F5 en archivos .tr
  const debugProvider = {
    provideDebugConfigurations() {
      return [
        {
          type: 'tria',
          request: 'launch',
          name: 'TRIA: Debug archivo actual',
          program: '${file}',
          mode: 'run',
          console: 'internalConsole'
        }
      ];
    },
    resolveDebugConfiguration(folder, config) {
      if (!config.type && !config.request && !config.name) {
        const editor = vscode.window.activeTextEditor;
        if (editor && editor.document.languageId === 'tria') {
          config.type = 'tria';
          config.name = 'TRIA: Debug archivo actual';
          config.request = 'launch';
          config.program = editor.document.uri.fsPath;
          config.mode = 'run';
          config.console = 'internalConsole';
        }
      }
      if (!config.program && vscode.window.activeTextEditor) {
        config.program = vscode.window.activeTextEditor.document.uri.fsPath;
      }
      return config;
    }
  };

  context.subscriptions.push(
    vscode.debug.registerDebugConfigurationProvider('tria', debugProvider)
  );

  context.subscriptions.push(
    vscode.debug.registerDebugAdapterDescriptorFactory('tria', {
      createDebugAdapterDescriptor() {
        return new vscode.DebugAdapterInlineImplementation(
          new TriaDebugSession(diagnosticCollection)
        );
      }
    })
  );

  // 3. Comandos de barra superior (Run / Debug / Tokens / Parse / theme.json)
  context.subscriptions.push(
    vscode.commands.registerCommand('tria.debugFile', async (resourceUri) => {
      const filePath = await getTargetTriaFile(resourceUri);
      if (!filePath) return;

      const folder = vscode.workspace.getWorkspaceFolder(vscode.Uri.file(filePath));
      await vscode.debug.startDebugging(folder, {
        type: 'tria',
        request: 'launch',
        name: `TRIA Debug (${path.basename(filePath)})`,
        program: filePath,
        mode: 'run',
        console: 'internalConsole'
      });
    })
  );

  context.subscriptions.push(
    vscode.commands.registerCommand('tria.runFile', (uri) => runInTerminalMode('run', uri))
  );

  context.subscriptions.push(
    vscode.commands.registerCommand('tria.showTokens', (uri) => runInTerminalMode('tokens', uri))
  );

  context.subscriptions.push(
    vscode.commands.registerCommand('tria.verifySyntax', (uri) => runInTerminalMode('parse', uri))
  );

  context.subscriptions.push(
    vscode.commands.registerCommand('tria.openThemeJson', async () => {
      const themePath = resolveThemeJsonPath(context);
      const doc = await vscode.workspace.openTextDocument(themePath);
      await vscode.window.showTextDocument(doc);
    })
  );

  context.subscriptions.push(
    vscode.commands.registerCommand('tria.resetThemeJson', async () => {
      const themePath = resolveThemeJsonPath(context);
      fs.writeFileSync(themePath, `${JSON.stringify(DEFAULT_THEME, null, 2)}\n`, 'utf8');
      await syncColorsFromThemeJson(context, true);
      vscode.window.showInformationMessage('TRIA: Colores restaurados a valores por defecto.');
    })
  );
}

function deactivate() {}

module.exports = {
  activate,
  deactivate
};
