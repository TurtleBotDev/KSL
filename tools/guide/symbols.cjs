// Read the same TypeScript types that players use for completions.
const ts = require("typescript");
const path = require("node:path");
const file = path.resolve(__dirname, "../../Programs/ksl.d.ts");
const program = ts.createProgram([file], {
    target: ts.ScriptTarget.ES2020, types: [], strict: true, lib: ["lib.es2020.d.ts"]
});
const checker = program.getTypeChecker();
const source = program.getSourceFile(file);
const moduleNode = source.statements.find(ts.isModuleDeclaration);
const results = {};
const compact = s => s.replace(/\s+/g, " ").trim();
const docs = sym => compact(ts.displayPartsToString(sym.getDocumentationComment(checker)));
const flags = ts.TypeFormatFlags.NoTruncation | ts.TypeFormatFlags.WriteArrowStyleSignature;
function members(type, prefix, rows, depth) {
    if (depth > 4) return;
    for (const symbol of type.getProperties()) {
        const node = symbol.valueDeclaration || symbol.declarations?.[0];
        if (!node || node.getSourceFile() !== source) continue;
        const name = prefix + "." + symbol.name;
        const field = checker.getTypeOfSymbolAtLocation(symbol, node);
        const target = checker.getNonNullableType(field);
        const fn = target.getCallSignatures()[0];
        const text = fn ? checker.signatureToString(fn, node, flags) : checker.typeToString(field, node, flags);
        rows.push({name, signature: compact(text), description: docs(symbol), method: !!fn});
        if (!fn && (target.flags & ts.TypeFlags.Object) && !checker.isTupleType(target) && !checker.isArrayType(target)) {
            members(target, name, rows, depth + 1);
        }
    }
}
for (const decl of moduleNode.body.statements) {
    if (!ts.isVariableStatement(decl)) continue;
    const node = decl.declarationList.declarations[0];
    const group = node.name.text;
    const rows = results[group] = [];
    members(checker.getTypeAtLocation(node), group, rows, 0);
    if (!rows.length) rows.push({name:group,signature:node.type.getText(),description:docs(checker.getSymbolAtLocation(node.name))});
}
process.stdout.write(JSON.stringify(results));
