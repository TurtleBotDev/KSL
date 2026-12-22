function compile(files) {
    const factories = [];
    for (const [name, source] of files) {
        const result = ts.transpileModule(source, {
            fileName: name,
            reportDiagnostics: true,
            compilerOptions: {
                target: ts.ScriptTarget.ES2020,
                module: ts.ModuleKind.CommonJS,
                isolatedModules: true,
                alwaysStrict: true
            }
        });
        for (const d of result.diagnostics || []) {
            if (d.category !== ts.DiagnosticCategory.Error) continue;
            const pos = d.file && d.file.getLineAndCharacterOfPosition(d.start || 0);
            const where = pos ? name + ":" + (pos.line + 1) + ":" + (pos.character + 1) : name;
            throw Error(where + " " + ts.flattenDiagnosticMessageText(d.messageText, "\n"));
        }
        factories.push("[" + JSON.stringify(name) + ",function(require,module,exports){\n" +
            result.outputText + "\n" + (name === "main.ts" ?
            "if(typeof main==='function') module.exports.main=main;\n" : "") + "}]");
    }
    return "install(new Map([" + factories.join(",") + "]))";
}
