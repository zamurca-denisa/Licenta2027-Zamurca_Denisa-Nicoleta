# Execuție C++17 în dezvoltarea locală

```powershell
docker pull gcc:14.3.0-bookworm@sha256:5e927c284bf55a7dc796262e311a0703344f62f41f5621eb56843111b1d37e15
```

Pentru o soluție cu `language: "C++"`, fiecare caz de test folosește un container Linux nou din imaginea oficială GCC. Imaginea trebuie să fie disponibilă local înainte de pornirea workerului. Executorul folosește `--pull=never`.

| Limită | Compilare | Execuție |
|---|---|---|
| Comandă | `g++ -std=c++17 -O0 -x c++ - -o /build/program` | `/build/program` |
| Timp de perete | 20 secunde | 5 secunde |
| Memorie (inclusiv swap) | 512 MiB | 128 MiB |
| CPU și număr de procese/fire | 0,5 CPU și 32 | 0,5 CPU și 32 |
| Output capturat | 64 KiB de diagnostice | 64 KiB cumulat pentru stdout și stderr |

Sursa și stdin sunt limitate fiecare la 64 KiB UTF-8. Compilatorul primește doar sursa. După compilare, Docker reduce limita de memorie a containerului înainte ca programul să primească datele testului. Diagnosticele GCC sunt disponibile intern în `CompilerDiagnostics`; evaluatorul compară exclusiv stdout-ul programului și persistă doar verdictul și metadatele testului.

Ambele faze folosesc UID/GID 65534, fără rețea externă, fără capabilități Linux, cu `no-new-privileges` și sistem rădăcină read-only. Fișierele temporare ale GCC sunt în `/tmp` (tmpfs noexec, 8 MiB). Binarul se află în `/build`, un tmpfs executabil de 16 MiB, eliminat odată cu containerul. Nu sunt montate directoare ale gazdei. Aceleași două locuri de execuție sunt împărțite între Python și C++.

Prima versiune recompilează pentru fiecare caz. Acest lucru mărește durata evaluărilor cu multe teste, dar izolează sistemul de fișiere al fiecărei încercări și evită stocarea sau transferul binarelor. Un eșec GCC produce `CompilationError` pentru caz și contribuie la numărul de teste eșuate. Depășirea timpului sau a bugetului de output are verdictul dedicat, inclusiv în faza de compilare. Lipsa imaginii produce `ExecutorUnavailable`.
