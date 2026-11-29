# Arranca ./iniciar-app.sh en una sesión propia (setsid), para que no reciba SIGHUP al cerrarse la terminal.
# Uso: python3 iniciar-app-desacoplada.py [--bd-limpia]    → log en .qa-app.log
import os, subprocess, sys
os.chdir(os.path.dirname(os.path.abspath(__file__)))
if os.fork() == 0:
    os.setsid()
    subprocess.Popen(['./iniciar-app.sh', *sys.argv[1:]], stdout=open('.qa-app.log', 'w'), stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)
    os._exit(0)
