import { DurableObject } from "cloudflare:workers";

const PORT = 8080;
const INACTIVITY_TIMEOUT_MS = 10 * 60 * 1000;

function requireSecret(env, name) {
    const value = env[name];
    if (typeof value !== "string" || value.trim() === "") {
        throw new Error(`Missing Cloudflare Worker secret: ${name}`);
    }

    return value;
}

export class BulkUpContainer extends DurableObject {
    starting;
    ready;

    constructor(ctx, env) {
        super(ctx, env);
        this.starting = undefined;
        this.ready = false;
    }

    async fetch(request) {
        this.starting ??= this.ensureReady().finally(() => {
            this.starting = undefined;
        });
        await this.starting;

        const url = new URL(request.url);
        url.protocol = "http:";
        url.host = "container";
        const forwarded = new Request(url, request);
        forwarded.headers.delete("host");
        forwarded.headers.set("X-Forwarded-Proto", new URL(request.url).protocol.slice(0, -1));

        const clientIp = request.headers.get("CF-Connecting-IP");
        if (clientIp) {
            forwarded.headers.set("X-Forwarded-For", clientIp);
        } else {
            forwarded.headers.delete("X-Forwarded-For");
        }

        try {
            return await this.ctx.container.getTcpPort(PORT).fetch(forwarded);
        } catch (error) {
            this.ready = false;
            throw error;
        }
    }

    async ensureReady() {
        const container = this.ctx.container;
        if (!container) {
            throw new Error("BulkUp requires a Cloudflare Container binding.");
        }
        if (this.ready && container.running) {
            return;
        }

        this.ready = false;
        await container.setInactivityTimeout(INACTIVITY_TIMEOUT_MS);
        if (!container.running) {
            container.start({
                image: container.images.base,
                instance: "basic",
                enableInternet: true,
                env: {
                    ASPNETCORE_ENVIRONMENT: "Production",
                    PORT: String(PORT),
                    "Database__Provider": "Postgres",
                    "ConnectionStrings__BulkUp": requireSecret(this.env, "BULKUP_DATABASE_URL"),
                    "Supabase__Url": requireSecret(this.env, "SUPABASE_URL"),
                    "Supabase__AnonKey": requireSecret(this.env, "SUPABASE_ANON_KEY"),
                },
            });
        }

        const port = container.getTcpPort(PORT);
        let lastError;
        for (let attempt = 0; attempt < 100; attempt++) {
            try {
                const response = await port.fetch("http://container/healthz", {
                    signal: AbortSignal.timeout(1000),
                });
                await response.body?.cancel();
                if (response.ok) {
                    this.ready = true;
                    return;
                }

                lastError = new Error(`BulkUp readiness check returned ${response.status}.`);
            } catch (error) {
                lastError = error;
            }

            await scheduler.wait(200);
        }

        throw new Error("BulkUp container did not become ready on port 8080.", { cause: lastError });
    }
}

export default {
    fetch(request, env) {
        return env.BULKUP_CONTAINER.getByName("bulkup-production").fetch(request);
    },
};
