/* Peramban: about:certificate, what the padlock shows. The engine's own page
 * needs OpenSSL; this one reads the same chain with Mbed TLS. */
#include "p.h"
#include <mbedtls/x509_crt.h>
#include <mbedtls/oid.h>
#include <mbedtls/sha256.h>
#include <mbedtls/ecp.h>
#include "netsurf/ssl_certs.h"
#include "utils/messages.h"
#include "content/fetchers/about/private.h"
#include "content/fetchers/about/certificate.h"

struct page { char *s; size_t n, cap; };
static void put(struct page *p, const char *s, size_t n)
{
    if (p->n + n + 1 > p->cap) {
        size_t cap = (p->n + n) * 2 + 4096;
        char *more = realloc(p->s, cap);
        if (!more) return;
        p->s = more;
        p->cap = cap;
    }
    memcpy(p->s + p->n, s, n);
    p->s[p->n += n] = 0;
}
static void raw(struct page *p, const char *s) { put(p, s, strlen(s)); }
static void safe(struct page *p, const unsigned char *s, size_t n) /* names come from outside */
{
    for (size_t i = 0; i < n; i++)
        if (s[i] == '<') raw(p, "&lt;");
        else if (s[i] == '&') raw(p, "&amp;");
        else if (s[i] == '"') raw(p, "&quot;");
        else if (s[i] >= ' ') put(p, (const char *)s + i, 1);
}
static void row(struct page *p, const char *name) { raw(p, "<tr><th>"); raw(p, name); raw(p, "</th><td>"); }
static void hex(struct page *p, const unsigned char *s, size_t n)
{
    char b[4];
    raw(p, "<code>");
    for (size_t i = 0; i < n; i++) { snprintf(b, sizeof b, i ? ":%02X" : "%02X", s[i]); raw(p, b); if (i % 16 == 15 && i + 1 < n) raw(p, "<br>"); }
    raw(p, "</code>");
}

static const mbedtls_x509_name *part(const mbedtls_x509_name *n, const char *want)
{
    for (; n; n = n->next) {
        const char *id = NULL;
        if (mbedtls_oid_get_attr_short_name(&n->oid, &id) == 0 && id && !strcmp(id, want)) return n;
    }
    return NULL;
}
static void name(struct page *p, const mbedtls_x509_name *n)
{
    static const char *const parts[][2] = { { "CN", "Nama" }, { "O", "Organisasi" }, { "OU", "Bagian" }, { "L", "Kota" }, { "ST", "Provinsi" }, { "C", "Negara" } };
    for (size_t i = 0; i < sizeof parts / sizeof *parts; i++) {
        const mbedtls_x509_name *v = part(n, parts[i][0]);
        if (!v || !v->val.len) continue;
        row(p, parts[i][1]);
        safe(p, v->val.p, v->val.len);
        raw(p, "</td></tr>");
    }
}
static void title(struct page *p, const mbedtls_x509_crt *c)
{
    const mbedtls_x509_name *v = part(&c->subject, "CN");
    if (!v) v = part(&c->subject, "O");
    if (v) safe(p, v->val.p, v->val.len);
    else raw(p, "Sertifikat tanpa nama");
}
static void date(struct page *p, const mbedtls_x509_time *t)
{
    static const char *const months[] = { "Januari", "Februari", "Maret", "April", "Mei", "Juni", "Juli", "Agustus", "September", "Oktober", "November", "Desember" };
    char b[64];
    snprintf(b, sizeof b, "%d %s %d pukul %02d.%02d UTC", t->day, months[(t->mon - 1) % 12u], t->year, t->hour, t->min);
    raw(p, b);
}

static void one(struct page *p, const unsigned char *der, size_t n, ssl_cert_err err, size_t depth, size_t of)
{
    mbedtls_x509_crt c;
    char b[160];
    mbedtls_x509_crt_init(&c);
    raw(p, "<section>");
    if (!der || mbedtls_x509_crt_parse_der(&c, der, n)) {
        raw(p, "<h2>Sertifikat ini tidak terbaca</h2></section>");
        mbedtls_x509_crt_free(&c);
        return;
    }
    raw(p, "<p class=\"part\">");
    raw(p, depth == 0 ? "Situs ini" : depth + 1 == of ? "Penerbit utama" : "Penerbit perantara");
    raw(p, "</p><h2>");
    title(p, &c);
    raw(p, "</h2>");
    if (err != SSL_CERT_ERR_OK) { raw(p, "<p class=\"bad\">"); raw(p, messages_get_sslcode(err)); raw(p, "</p>"); }
    raw(p, "<h3>Untuk</h3><table>");
    name(p, &c.subject);
    raw(p, "</table><h3>Diterbitkan oleh</h3><table>");
    name(p, &c.issuer);
    raw(p, "</table><h3>Masa berlaku</h3><table>");
    row(p, "Mulai");
    date(p, &c.valid_from);
    raw(p, "</td></tr>");
    row(p, "Sampai");
    date(p, &c.valid_to);
    raw(p, "</td></tr></table>");
    if (mbedtls_x509_crt_has_ext_type(&c, MBEDTLS_X509_EXT_SUBJECT_ALT_NAME)) {
        raw(p, "<h3>Berlaku untuk situs</h3><p class=\"sites\">");
        int shown = 0;
        for (const mbedtls_x509_sequence *s = &c.subject_alt_names; s && shown < 100; s = s->next) {
            mbedtls_x509_subject_alternative_name san;
            if (mbedtls_x509_parse_subject_alt_name(&s->buf, &san)) continue;
            if (san.type == MBEDTLS_X509_SAN_DNS_NAME) { if (shown++) raw(p, ", "); safe(p, san.san.unstructured_name.p, san.san.unstructured_name.len); }
            else if (san.type == MBEDTLS_X509_SAN_IP_ADDRESS && san.san.unstructured_name.len == 4) {
                const unsigned char *a = san.san.unstructured_name.p;
                snprintf(b, sizeof b, "%s%d.%d.%d.%d", shown++ ? ", " : "", a[0], a[1], a[2], a[3]);
                raw(p, b);
            }
            mbedtls_x509_free_subject_alt_name(&san);
        }
        raw(p, "</p>");
    }
    raw(p, "<h3>Rincian</h3><table>");
    row(p, "Kunci publik");
    const char *curve = NULL;
    if (mbedtls_pk_can_do(&c.pk, MBEDTLS_PK_ECKEY)) {
        const mbedtls_ecp_curve_info *info = mbedtls_ecp_curve_info_from_grp_id(mbedtls_pk_ec(c.pk)->MBEDTLS_PRIVATE(grp).id);
        if (info) curve = info->name;
    }
    snprintf(b, sizeof b, "%s, %d bit%s%s", mbedtls_pk_get_name(&c.pk), (int)mbedtls_pk_get_bitlen(&c.pk), curve ? ", " : "", curve ? curve : "");
    raw(p, b);
    raw(p, "</td></tr>");
    const char *way = NULL;
    if (mbedtls_oid_get_sig_alg_desc(&c.sig_oid, &way) == 0 && way) { row(p, "Tanda tangan"); raw(p, way); raw(p, "</td></tr>"); }
    row(p, "Nomor seri");
    hex(p, c.serial.p, c.serial.len);
    raw(p, "</td></tr>");
    row(p, "Sidik SHA-256");
    unsigned char sum[32];
    mbedtls_sha256(der, n, sum, 0);
    hex(p, sum, sizeof sum);
    raw(p, "</td></tr></table></section>");
    mbedtls_x509_crt_free(&c);
}

bool fetch_about_certificate_handler(struct fetch_about_context *ctx)
{
    struct cert_chain *chain = NULL;
    struct page p = { 0 };
    fetch_about_set_http_code(ctx, 200);
    if (fetch_about_send_header(ctx, "Content-Type: text/html; charset=utf-8")) return false;
    raw(&p, "<!DOCTYPE html><html lang=\"id\"><head><meta charset=\"utf-8\"><title>Sertifikat</title><link rel=\"stylesheet\" href=\"resource:internal.css\"></head><body id=\"certificate\"><h1>Sertifikat situs</h1>");
    if (cert_chain_from_query(fetch_about_get_url(ctx), &chain) != NSERROR_OK || !chain || !chain->depth) raw(&p, "<p>Halaman ini tidak membawa sertifikat.</p>");
    else {
        raw(&p, "<p class=\"part\">Sertifikat menyatakan siapa pemilik situs. Tiap sertifikat dijamin oleh penerbit di bawahnya, sampai ke penerbit yang dipercaya Peramban.</p>");
        for (size_t i = 0; i < chain->depth; i++) one(&p, chain->certs[i].der, chain->certs[i].der_length, chain->certs[i].err, i, chain->depth);
    }
    raw(&p, "</body></html>");
    bool ok = p.s && fetch_about_senddata(ctx, (const uint8_t *)p.s, p.n) == NSERROR_OK;
    if (ok) fetch_about_send_finished(ctx);
    free(p.s);
    if (chain) cert_chain_free(chain);
    return ok;
}
