#!/usr/bin/env python3
"""Testa o comando sky com cópias dos arquivos reais do Equalizer APO. Uso: testar.py [caminho do sky.exe]"""
import json, os, shutil, subprocess, sys, tempfile, unittest
from pathlib import Path

RAIZ = Path(__file__).resolve().parent
EXE = str(Path(sys.argv.pop(1)).resolve()) if len(sys.argv) > 1 else str(RAIZ.parent / "comando/bin/Release/net481/sky.exe")
ORIGINAIS = RAIZ / "apo-original"


def som(arquivo):
    return [l.strip() for l in arquivo.read_text(encoding="utf-8").splitlines() if l.strip() and not l.startswith("#")]


def som_por_saida(apo):
    """O que cada saída do Windows recebe, seguindo os Include."""
    saida, resultado = None, {}
    for linha in som(apo / "config.txt"):
        chave, valor = linha.split(": ", 1)
        if chave == "Device":
            saida = valor
        else:
            assert chave == "Include", linha
            resultado[saida] = som(apo / valor)
    return resultado


class Sky(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp)
        self.apo, self.pasta = self.tmp / "apo", self.tmp / "perfis"
        shutil.copytree(ORIGINAIS, self.apo)

    def sky(self, *args, ok=True):
        base = [EXE] if os.name == "nt" else ["mono", EXE]
        r = subprocess.run([*base, *args, "--pasta", str(self.pasta), "--apo", str(self.apo)], capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(r.returncode == 0, ok, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def ver(self, perfil):
        return json.loads(self.sky("ver", perfil, "--json"))

    def comecar(self):
        """Parte dos perfis de exemplo, que dão o mesmo som dos arquivos originais do APO."""
        self.pasta.mkdir()
        shutil.copy(RAIZ / "perfis-exemplo.json", self.pasta / "perfis.json")
        self.sky("aplicar")

    def test_exemplo_tem_o_som_original(self):
        antes = som_por_saida(self.apo)
        self.comecar()
        self.assertEqual(som_por_saida(self.apo), antes)
        for id, arquivo in [("panasonic-jogo", "Panasonic Jogos.txt"), ("panasonic-musica", "Panasonic Musica.txt"), ("panasonic-filmes", "Panasonic Filmes.txt")]:
            self.sky("usar", id)
            self.assertEqual(som_por_saida(self.apo)["Caixas High Definition"], som(ORIGINAIS / arquivo))

    def test_importar_mantem_o_som(self):
        antes = som_por_saida(self.apo)
        self.sky("importar")
        self.assertEqual(som_por_saida(self.apo), antes)
        aparelhos = json.loads(self.sky("estado", "--json"))["aparelhos"]
        self.assertEqual([(a["id"], a["saida"], a["perfilAtivo"]) for a in aparelhos][0], ("headphones-baseus", "Headphones Baseus", "headphones-baseus-baseus-bc1"))
        self.assertEqual(len(aparelhos), 3)

    def test_importar_guarda_backup_e_nao_toca_nos_originais(self):
        self.sky("importar")
        [copia] = (self.pasta / "backup").iterdir()
        for f in ORIGINAIS.iterdir():
            self.assertEqual((copia / f.name).read_bytes(), f.read_bytes())
            if f.name != "config.txt":
                self.assertEqual((self.apo / f.name).read_bytes(), f.read_bytes())
        self.assertIn("já foram importados", self.sky("importar", ok=False))
        self.assertIn("já foram importados", self.sky("importar", "--do-zero", ok=False))

    def test_importar_recusa_o_que_nao_conhece(self):
        for arquivo, extra in [("Baseus BC1.txt", "Filter: ON HP Fc 40 Hz\n"), ("config.txt", "Preamp: -3 dB\n"), ("config.txt", "Device: all\nInclude: Baseus BC1.txt\n"), ("config.txt", "Device: X\nInclude: sumiu.txt\n")]:
            original = (self.apo / arquivo).read_text(encoding="utf-8")
            (self.apo / arquivo).write_text(original + "\n" + extra, encoding="utf-8")
            config = (self.apo / "config.txt").read_bytes()
            self.assertIn("--do-zero", self.sky("importar", ok=False))
            self.assertEqual((self.apo / "config.txt").read_bytes(), config)
            self.assertFalse(self.pasta.exists())
            (self.apo / arquivo).write_text(original, encoding="utf-8")

    def test_primeiro_uso_com_o_apo_recem_instalado(self):
        # O config.txt que vem com o Equalizer APO.
        shutil.rmtree(self.apo); self.apo.mkdir()
        padrao = "Preamp: -6 dB\nInclude: example.txt\nGraphicEQ: 25 0; 40 0; 63 0\n"
        (self.apo / "config.txt").write_text(padrao, encoding="utf-8")
        self.sky("importar", ok=False)
        self.assertIn("Nenhum aparelho ainda", self.sky("importar", "--do-zero"))
        self.assertEqual(som(self.apo / "config.txt"), [])
        [copia] = (self.pasta / "backup").iterdir()
        self.assertEqual((copia / "config.txt").read_text(encoding="utf-8"), padrao)

    def test_primeiro_uso_sem_config_e_sem_apo(self):
        (self.apo / "config.txt").unlink()
        self.sky("importar")
        self.assertEqual(json.loads(self.sky("estado", "--json"))["aparelhos"], [])
        shutil.rmtree(self.pasta); shutil.rmtree(self.apo)
        for args in ("importar",), ("importar", "--do-zero"):
            self.assertIn("sourceforge.net/projects/equalizerapo", self.sky(*args, ok=False))
        self.assertFalse(self.pasta.exists())

    def test_editar_protege_e_desfazer_volta(self):
        self.comecar()
        antes = som_por_saida(self.apo)
        self.sky("editar", "baseus-bc1", "--banda", "62=6", "--graves", "5")
        p = self.ver("baseus-bc1")
        self.assertEqual((p["bandas"][0], p["graves"]), (6, 5))
        self.assertLess(p["preamp"], -10)
        self.assertNotIn("pode distorcer", self.sky("ver", "baseus-bc1"))
        depois = som_por_saida(self.apo)
        self.assertNotEqual(depois["Headphones Baseus"], antes["Headphones Baseus"])
        self.assertEqual(depois["24G50F"], antes["24G50F"])
        self.assertIn("Claude: Editou baseus-bc1", self.sky("historico"))
        self.sky("desfazer")
        self.assertEqual(som_por_saida(self.apo), antes)
        self.assertIn("Não há nada", self.sky("desfazer", ok=False))

    def test_desfazer_varias_vezes(self):
        self.comecar()
        fotos = []
        for g in "1", "2", "3":
            fotos.append(som_por_saida(self.apo))
            self.sky("editar", "caixinhas-24", "--graves", g)
        for foto in reversed(fotos):
            self.sky("desfazer")
            self.assertEqual(som_por_saida(self.apo), foto)

    def test_aviso_e_correcao(self):
        self.comecar()
        estado = self.sky("estado")
        self.assertEqual(estado.count("pode distorcer"), 3)
        self.sky("corrigir", "panasonic-filmes")
        self.assertEqual(self.ver("panasonic-filmes")["preamp"], -3.5)

    def test_desligar_e_ligar(self):
        self.comecar()
        antes = som_por_saida(self.apo)
        self.sky("desligar")
        self.assertEqual(som(self.apo / "config.txt"), [])
        self.sky("ligar")
        self.assertEqual(som_por_saida(self.apo), antes)

    def test_criar(self):
        self.comecar()
        self.sky("criar", "panasonic-show", "--nome", "Show", "--copiar", "panasonic-musica")
        self.sky("usar", "panasonic-show")
        self.assertEqual(self.ver("panasonic-show")["nome"], "Show")
        self.assertIn("Já existe", self.sky("criar", "panasonic-show", "--nome", "X", "--copiar", "panasonic-musica", ok=False))

    def test_criar_em_outro_aparelho_e_excluir(self):
        self.comecar()
        antes = som_por_saida(self.apo)
        self.sky("criar", "bc1-jogo", "--nome", "Jogo", "--copiar", "panasonic-jogo", "--aparelho", "bc1")
        self.assertEqual(self.ver("bc1-jogo")["aparelho"], "bc1")
        self.sky("usar", "bc1-jogo")
        self.assertIn("está em uso", self.sky("excluir", "bc1-jogo", ok=False))
        self.sky("usar", "baseus-bc1")
        self.sky("excluir", "bc1-jogo")
        self.assertEqual(som_por_saida(self.apo), antes)
        self.sky("criar", "x", "--nome", "X", "--copiar", "panasonic-jogo", "--aparelho", "nada", ok=False)

    def test_baixa_latencia_nao_muda_o_som(self):
        self.comecar()
        antes = som_por_saida(self.apo)
        self.sky("latencia", "bc1", "ligar")
        self.assertTrue(json.loads(self.sky("estado", "--json"))["aparelhos"][0]["baixaLatencia"])
        self.assertEqual(som_por_saida(self.apo), antes)
        self.sky("latencia", "bc1", "talvez", ok=False)

    def test_amplificar_soma_ao_volume_do_aparelho(self):
        self.comecar()
        antes = som_por_saida(self.apo)
        self.assertIn("amplificado para 200%", self.sky("amplificar", "panasonic", "200"))
        for perfil in "panasonic-filmes", "panasonic-jogo":
            self.sky("usar", perfil)
            p, linhas = self.ver(perfil), som_por_saida(self.apo)
            self.assertEqual(linhas["Caixas High Definition"][0], f"Preamp: {round(p['preamp'] + 6, 2):g} dB")
            self.assertEqual(linhas["Headphones Baseus"], antes["Headphones Baseus"])
        self.sky("usar", "panasonic-filmes")
        self.assertEqual(som_por_saida(self.apo)["Caixas High Definition"][1:], antes["Caixas High Definition"][1:])
        self.assertIn("amplificado para 1000%", self.sky("amplificar", "panasonic", "1000"))
        self.sky("amplificar", "panasonic", "100%")
        self.assertEqual(som_por_saida(self.apo), antes)

    def test_entradas_invalidas_nao_mudam_nada(self):
        self.comecar()
        antes = (self.pasta / "perfis.json").read_bytes(), som_por_saida(self.apo)
        for args in [("editar", "baseus-bc1", "--graves", "40"), ("editar", "baseus-bc1", "--graves", "NaN"), ("editar", "baseus-bc1", "--bandas", "1,2"),
                     ("editar", "baseus-bc1", "--banda", "99=1"), ("editar", "nada", "--graves", "1"), ("usar", "nada"), ("editar", "baseus-bc1"),
                     ("criar", "../fora", "--nome", "X", "--copiar", "baseus-bc1"), ("usar", "baseus-bc1", "sobra"), ("amplificar", "bc1", "1001"), ("amplificar", "bc1", "50"), ("amplificar", "bc1", "NaN"), ("amplificar", "nada", "200"), ("voar",)]:
            self.sky(*args, ok=False)
        self.assertEqual(((self.pasta / "perfis.json").read_bytes(), som_por_saida(self.apo)), antes)
        self.assertIn("Nenhuma mudança", self.sky("historico"))

    def test_config_trocado_por_fora_e_guardado(self):
        self.comecar()
        (self.apo / "config.txt").write_text("Include: baseus-bc1.txt\n", encoding="utf-8")
        self.sky("aplicar")
        copias = [(c / "config.txt").read_text(encoding="utf-8") for c in (self.pasta / "backup").iterdir()]
        self.assertIn("Include: baseus-bc1.txt\n", copias)

    def test_json_editado_a_mao_com_erro_e_recusado(self):
        self.comecar()
        arquivo = self.pasta / "perfis.json"
        config = (self.apo / "config.txt").read_bytes()
        arquivo.write_text(arquivo.read_text(encoding="utf-8").replace('"graves": 2.8', '"graves": 99'), encoding="utf-8")
        self.assertIn("graves deve ficar", self.sky("aplicar", ok=False))
        arquivo.write_text("{ quebrado", encoding="utf-8")
        self.sky("aplicar", ok=False)
        self.assertEqual((self.apo / "config.txt").read_bytes(), config)


if __name__ == "__main__":
    unittest.main()
