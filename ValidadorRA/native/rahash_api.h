/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca nativa rahash: API C exportada para o app .NET
 * @author amaro-netto / Amaro Amarante da Silva Netto
 * @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
 * @contact contato@amaronetto.com.br
 * @date 01/12/2026
 * * SOBRE OS DIREITOS AUTORAIS:
 * A arquitetura, design estrutural e desenvolvimento deste módulo foram
 * realizados pelo autor supracitado. Este arquivo integra um fork do
 * RALibretro e é distribuído sob a GNU GPL v3 (ver COPYING na raiz).
 * * Ficam resguardados os direitos morais do autor original, sendo vedada a
 * remoção deste aviso de autoria do código-fonte (Lei 9.609/1998).
 */

#ifndef RAHASH_API_H
#define RAHASH_API_H

#include <stddef.h>
#include <stdint.h>

#ifdef _WIN32
 #define RAHASH_EXPORT __declspec(dllexport)
 #define RAHASH_CALL __cdecl
#else
 #define RAHASH_EXPORT __attribute__((visibility("default")))
 #define RAHASH_CALL
#endif

#ifdef __cplusplus
extern "C" {
#endif

/* Versão da API (incrementa quando a assinatura muda). */
#define RAHASH_API_VERSION 1

/* Cada hash ocupa 33 bytes no buffer de saída (32 hex + '\0'). */
#define RAHASH_HASH_SIZE 33

RAHASH_EXPORT int RAHASH_CALL rahash_api_version(void);

/* Gera o(s) hash(es) RetroAchievements de um arquivo.
 *  console_id  : ID do console no rcheevos (ex.: 21 = PS2). 0 = detectar automaticamente.
 *  utf8_path   : caminho completo do arquivo, em UTF-8.
 *  out_hashes  : buffer de max_hashes * 33 bytes.
 *  out_consoles: (opcional) recebe o console de cada hash gerado (0 quando desconhecido).
 *  error       : (opcional) recebe a mensagem de erro do rcheevos.
 * Retorna a quantidade de hashes gerados (0 = falha). */
RAHASH_EXPORT int RAHASH_CALL rahash_hash_file(int console_id, const char* utf8_path,
    char* out_hashes, int* out_consoles, int max_hashes, char* error, int error_size);

/* Igual a rahash_hash_file, mas a partir de um bloco de memória (ex.: conteúdo
 * extraído de um .zip). utf8_name é usado só para detectar o tipo pela extensão. */
RAHASH_EXPORT int RAHASH_CALL rahash_hash_buffer(int console_id, const char* utf8_name,
    const uint8_t* buffer, size_t buffer_size,
    char* out_hashes, int* out_consoles, int max_hashes, char* error, int error_size);

#ifdef __cplusplus
}
#endif

#endif /* RAHASH_API_H */
