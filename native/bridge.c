#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "quickjs.h"
#include <stdlib.h>

#define API __declspec(dllexport)
typedef struct {
    JSRuntime *runtime;
    JSContext *ctx;
    ULONGLONG deadline;
    const char *text;
    bool timed_out;
} Machine;

static int interrupt(JSContext *ctx, void *data) {
    Machine *m = data;
    return m->timed_out |= GetTickCount64() >= m->deadline;
}

API Machine *ksl_new(int compiler) {
    Machine *m = calloc(1, sizeof(*m));
    if (!m) return NULL;
    m->runtime = JS_NewRuntime();
    if (!m->runtime) { free(m); return NULL; }
    // Host safety backstops only. No emulated CPU, disk quota or boot delay.
    JS_SetMemoryLimit(m->runtime, (compiler ? 384u : 96u) * 1024 * 1024);
    JS_SetMaxStackSize(m->runtime, compiler ? 2*1024*1024 : 384*1024);
    JS_SetCanBlock(m->runtime, false);
    m->ctx = JS_NewContext(m->runtime);
    if (!m->ctx) { JS_FreeRuntime(m->runtime); free(m); return NULL; }
    JS_SetInterruptHandler(m->runtime, interrupt, m);
    return m;
}

// No quickjs-libc, host modules, filesystem, networking or CLR access.
API int ksl_eval(Machine *m, const char *input, int bytes, int ms, const char **output, int *length) {
    JSContext *ctx = m->ctx;
    if (m->text) JS_FreeCString(ctx, m->text);
    m->deadline = GetTickCount64() + ms;
    m->timed_out = false;
    JS_UpdateStackTop(m->runtime);
    JSValue value = JS_Eval(ctx, input, bytes, "KSL", JS_EVAL_TYPE_GLOBAL);
    int error = JS_IsException(value);
    while (!error && JS_IsJobPending(m->runtime)) {
        JSContext *job;
        if (interrupt(ctx, m)) break;
        error = JS_ExecutePendingJob(m->runtime, &job) < 0;
    }
    if (error) {
        JS_FreeValue(ctx, value);
        value = JS_GetException(ctx);
    }
    size_t n = 0;
    m->text = JS_ToCStringLen(ctx, &n, value);
    JS_FreeValue(ctx, value);
    *output = m->text;
    *length = (int)n;
    if (m->timed_out) return 2;
    return error || !m->text;
}

API void ksl_free(Machine *m) {
    if (m->text) JS_FreeCString(m->ctx, m->text);
    JS_FreeContext(m->ctx);
    JS_FreeRuntime(m->runtime);
    free(m);
}
