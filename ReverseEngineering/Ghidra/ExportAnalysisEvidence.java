import ghidra.app.decompiler.DecompInterface;
import ghidra.app.decompiler.DecompileResults;
import ghidra.app.script.GhidraScript;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import ghidra.program.model.address.Address;
import java.io.*;
import java.util.*;

public class ExportAnalysisEvidence extends GhidraScript {
    @Override
    public void run() throws Exception {
        String outPath = getScriptArgs()[0];
        StringBuilder sb = new StringBuilder();
        Program p = currentProgram;
        sb.append("{\n");
        sb.append("  \"program_name\": \"" + esc(p.getName()) + "\",\n");
        sb.append("  \"language\": \"" + esc(p.getLanguageID().toString()) + "\",\n");
        sb.append("  \"compiler\": \"" + esc(p.getCompilerSpec().getCompilerSpecID().toString()) + "\",\n");
        sb.append("  \"executable_format\": \"" + esc(p.getExecutableFormat()) + "\",\n");
        sb.append("  \"image_base\": \"" + p.getImageBase().toString() + "\",\n");

        // Functions summary
        FunctionManager fm = p.getFunctionManager();
        int totalFuncs = fm.getFunctionCount();
        sb.append("  \"function_count\": " + totalFuncs + ",\n");

        // External imports
        SymbolTable st = p.getSymbolTable();
        List<String> imports = new ArrayList<>();
        SymbolIterator extIt = st.getExternalSymbols();
        while (extIt.hasNext()) {
            Symbol s = extIt.next();
            imports.add(s.getParentNamespace().getName() + "::" + s.getName());
        }
        Collections.sort(imports);
        sb.append("  \"import_count\": " + imports.size() + ",\n");
        sb.append("  \"imports\": [");
        for (int i = 0; i < Math.min(imports.size(), 150); i++) {
            if (i > 0) sb.append(", ");
            sb.append("\"" + esc(imports.get(i)) + "\"");
        }
        sb.append("],\n");

        // Defined strings (filter interesting ASCII/Unicode >= 6 chars)
        List<String> strs = new ArrayList<>();
        DataIterator di = p.getListing().getDefinedData(true);
        while (di.hasNext() && strs.size() < 250) {
            Data d = di.next();
            if (d.hasStringValue()) {
                Object v = d.getValue();
                if (v != null) {
                    String s = v.toString().replace("\r", " ").replace("\n", " ").trim();
                    if (s.length() >= 6 && s.length() <= 200) {
                        strs.add(d.getAddress().toString() + ": " + s);
                    }
                }
            }
        }
        sb.append("  \"sample_strings\": [\n");
        for (int i = 0; i < strs.size(); i++) {
            sb.append("    \"" + esc(strs.get(i)) + "\"" + (i + 1 < strs.size() ? "," : "") + "\n");
        }
        sb.append("  ],\n");

        // Non-thunk user/entry functions & sample decompilations (up to 40 named/largest interesting)
        List<Function> funcs = new ArrayList<>();
        FunctionIterator fi = fm.getFunctions(true);
        while (fi.hasNext()) {
            Function f = fi.next();
            if (!f.isThunk() && !f.isExternal()) {
                funcs.add(f);
            }
        }
        sb.append("  \"internal_function_count\": " + funcs.size() + ",\n");
        // Sort by body size descending for top functions
        funcs.sort((a, b) -> Long.compare(b.getBody().getNumAddresses(), a.getBody().getNumAddresses()));
        sb.append("  \"top_functions\": [\n");
        int lim = Math.min(funcs.size(), 40);
        for (int i = 0; i < lim; i++) {
            Function f = funcs.get(i);
            int refs = p.getReferenceManager().getReferenceCountTo(f.getEntryPoint());
            sb.append("    {\"name\": \"" + esc(f.getName()) + "\", \"entry\": \"" + f.getEntryPoint().toString() + "\", \"size\": " + f.getBody().getNumAddresses() + ", \"xrefs_to\": " + refs + "}" + (i + 1 < lim ? "," : "") + "\n");
        }
        sb.append("  ],\n");

        // Decompile entry point function if present
        DecompInterface ifc = new DecompInterface();
        ifc.openProgram(p);
        sb.append("  \"entry_decompilations\": [\n");
        Function entryFunc = fm.getFunctionContaining(p.getSymbolTable().getExternalEntryPointIterator().hasNext() ? p.getSymbolTable().getExternalEntryPointIterator().next() : p.getMinAddress());
        List<Function> toDecomp = new ArrayList<>();
        if (entryFunc != null) toDecomp.add(entryFunc);
        // Also pick up to 3 interesting functions that reference key strings (apk, qcdma, maint, delete, install, etc.)
        for (Function f : funcs) {
            if (toDecomp.size() >= 4) break;
            if (!toDecomp.contains(f) && f.getBody().getNumAddresses() > 80 && f.getBody().getNumAddresses() < 4000) {
                toDecomp.add(f);
            }
        }
        for (int i = 0; i < toDecomp.size(); i++) {
            Function f = toDecomp.get(i);
            DecompileResults res = ifc.decompileFunction(f, 30, monitor);
            String code = (res != null && res.decompileCompleted()) ? res.getDecompiledFunction().getC() : "// decompile failed";
            if (code.length() > 3500) code = code.substring(0, 3500) + "\n// ... truncated ...";
            sb.append("    {\"name\": \"" + esc(f.getName()) + "\", \"entry\": \"" + f.getEntryPoint().toString() + "\", \"c\": \"" + esc(code) + "\"}" + (i + 1 < toDecomp.size() ? "," : "") + "\n");
        }
        ifc.dispose();
        sb.append("  ]\n");
        sb.append("}\n");

        try (FileWriter fw = new FileWriter(outPath)) {
            fw.write(sb.toString());
        }
        println("Exported analysis to " + outPath);
    }

    private String esc(String s) {
        return s.replace("\\", "\\\\").replace("\"", "\\\"").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t");
    }
}
