/**
 * @project Validador RA (Validador de ROMs para RetroAchievements)
 * @module Biblioteca nativa rahash: geração de hashes com o rcheevos
 * @author amaro-netto / Amaro Amarante da Silva Netto
 * @company CTRL+3 · ctrl3.com.br (desenvolvedor da empresa)
 * @contact contato@amaronetto.com.br
 * @date 01/12/2026
 * * SOBRE OS DIREITOS AUTORAIS:
 * A arquitetura, design estrutural e desenvolvimento deste módulo foram
 * realizados pelo autor supracitado. Este arquivo integra um fork do
 * RALibretro e é distribuído sob a GNU GPL v3 (ver COPYING na raiz).
 * O suporte a CHD reutiliza src/HashCHD.cpp (Copyright (C) 2022 Jamiras, GPL v3)
 * e o hash usa o rcheevos (RetroAchievements, licença MIT).
 * * Ficam resguardados os direitos morais do autor original, sendo vedada a
 * remoção deste aviso de autoria do código-fonte (Lei 9.609/1998).
 */

#include "rahash_api.h"

#include <rc_hash.h>

#include <mutex>
#include <string>
#include <string.h>
#include <ctype.h>

#ifdef HAVE_CHD
void rc_hash_init_chd_cdreader();  /* definido em src/HashCHD.cpp */
#endif

/* Valor acima do maior console do rcheevos: o RAHasher usa isso para "detectar". */
#define RAHASH_MAX_CONSOLE 90

namespace
{
  struct CallContext
  {
    std::string error;
  };

  std::once_flag g_initOnce;
  /* O rcheevos usa um buffer estático ao gerar hash a partir da memória,
   * então todas as chamadas são serializadas por este mutex. */
  std::mutex g_hashMutex;

#ifdef HAVE_CHD
  rc_hash_cdreader_t g_chdReader;
#endif
  rc_hash_cdreader_t g_defaultReader;

  void RC_CCONV onError(const char* message, const rc_hash_iterator_t* iterator)
  {
    CallContext* ctx = static_cast<CallContext*>(iterator->userdata);
    if (!ctx || !message)
      return;

    if (!ctx->error.empty())
      ctx->error += " | ";
    ctx->error += message;
  }

  void initialize()
  {
    rc_hash_get_default_cdreader(&g_defaultReader);

#ifdef HAVE_CHD
    /* HashCHD.cpp só expõe a instalação global do leitor de CHD. Instala, copia
     * os ponteiros para uso por chamada e restaura o leitor padrão. */
    rc_hash_init_chd_cdreader();
    rc_hash_iterator_t probe;
    rc_hash_initialize_iterator(&probe, "probe.chd", NULL, 0);
    g_chdReader = probe.callbacks.cdreader;
    rc_hash_destroy_iterator(&probe);
    rc_hash_init_custom_cdreader(NULL);
#endif
  }

  bool hasExtension(const char* path, const char* ext)
  {
    if (!path)
      return false;

    const char* dot = strrchr(path, '.');
    if (!dot)
      return false;

    ++dot;
    while (*dot && *ext)
    {
      if (tolower((unsigned char)*dot) != tolower((unsigned char)*ext))
        return false;
      ++dot;
      ++ext;
    }
    return *dot == '\0' && *ext == '\0';
  }

  void copyError(const CallContext& ctx, char* error, int errorSize)
  {
    if (!error || errorSize <= 0)
      return;

    strncpy(error, ctx.error.c_str(), (size_t)errorSize - 1);
    error[errorSize - 1] = '\0';
  }

  int run(int consoleId, const char* path, const uint8_t* buffer, size_t bufferSize,
          char* outHashes, int* outConsoles, int maxHashes, char* error, int errorSize)
  {
    std::call_once(g_initOnce, initialize);

    if (error && errorSize > 0)
      error[0] = '\0';
    if (!path || !outHashes || maxHashes <= 0)
      return 0;

    std::lock_guard<std::mutex> guard(g_hashMutex);

    CallContext ctx;
    rc_hash_iterator_t iterator;
    rc_hash_initialize_iterator(&iterator, path, buffer, bufferSize);
    iterator.userdata = &ctx;
    iterator.callbacks.error_message = onError;

#ifdef HAVE_CHD
    iterator.callbacks.cdreader = hasExtension(path, "chd") ? g_chdReader : g_defaultReader;
#else
    iterator.callbacks.cdreader = g_defaultReader;
    if (hasExtension(path, "chd"))
    {
      rc_hash_destroy_iterator(&iterator);
      ctx.error = "Suporte a CHD nao compilado (HAVE_CHD)";
      copyError(ctx, error, errorSize);
      return 0;
    }
#endif

    int count = 0;
    char hash[33];

    if (consoleId <= 0 || consoleId > RAHASH_MAX_CONSOLE)
    {
      /* Detecção automática: tenta cada console compatível com a extensão. */
      while (count < maxHashes && rc_hash_iterate(hash, &iterator))
      {
        memcpy(outHashes + count * RAHASH_HASH_SIZE, hash, RAHASH_HASH_SIZE);
        if (outConsoles)
          outConsoles[count] = (iterator.index > 0) ? iterator.consoles[iterator.index - 1] : 0;
        ++count;
      }
    }
    else if (rc_hash_generate(hash, (uint32_t)consoleId, &iterator))
    {
      memcpy(outHashes, hash, RAHASH_HASH_SIZE);
      if (outConsoles)
        outConsoles[0] = consoleId;
      count = 1;
    }

    rc_hash_destroy_iterator(&iterator);

    if (count == 0 && ctx.error.empty())
      ctx.error = "Formato nao reconhecido para este console";

    copyError(ctx, error, errorSize);
    return count;
  }
}

extern "C" {

RAHASH_EXPORT int RAHASH_CALL rahash_api_version(void)
{
  return RAHASH_API_VERSION;
}

RAHASH_EXPORT int RAHASH_CALL rahash_hash_file(int console_id, const char* utf8_path,
    char* out_hashes, int* out_consoles, int max_hashes, char* error, int error_size)
{
  return run(console_id, utf8_path, NULL, 0, out_hashes, out_consoles, max_hashes, error, error_size);
}

RAHASH_EXPORT int RAHASH_CALL rahash_hash_buffer(int console_id, const char* utf8_name,
    const uint8_t* buffer, size_t buffer_size,
    char* out_hashes, int* out_consoles, int max_hashes, char* error, int error_size)
{
  if (!buffer || buffer_size == 0)
    return 0;

  return run(console_id, utf8_name, buffer, buffer_size, out_hashes, out_consoles, max_hashes, error, error_size);
}

} /* extern "C" */
