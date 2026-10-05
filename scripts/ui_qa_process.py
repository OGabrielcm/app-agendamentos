from pathlib import Path
import os
import shlex
import shutil
import subprocess

PROC = Path('/proc')


def validate_api_process(pid, dll):
    if not isinstance(pid, int) or isinstance(pid, bool) or pid < 1:
        raise ValueError('O manifesto não identifica um processo API QA válido.')
    installed = shutil.which('dotnet')
    if not installed:
        raise ValueError('O executável dotnet não está disponível.')
    expected = Path(installed).resolve(strict=True)
    try:
        if PROC.is_dir():
            executable = (PROC / str(pid) / 'exe').resolve(strict=True)
            command = (PROC / str(pid) / 'cmdline').read_bytes()
            if not command.endswith(b'\0'):
                raise ValueError('Os argumentos do processo QA não puderam ser confirmados.')
            arguments = [os.fsdecode(value) for value in command.split(b'\0')[:-1]]
        else:
            executable_result = subprocess.run(['ps', '-ww', '-p', str(pid), '-o', 'comm='], capture_output=True, text=True)
            arguments_result = subprocess.run(['ps', '-ww', '-p', str(pid), '-o', 'command='], capture_output=True, text=True)
            executable_name = executable_result.stdout.strip()
            if executable_result.returncode or arguments_result.returncode or not Path(executable_name).is_absolute():
                raise ValueError('O executável do processo QA não pôde ser confirmado.')
            executable = Path(executable_name).resolve(strict=True)
            arguments = shlex.split(arguments_result.stdout.strip())
        invoked = arguments[0] if arguments else ''
        correct_invocation = invoked == 'dotnet' or (Path(invoked).is_absolute() and Path(invoked).resolve() == expected)
        if executable != expected or len(arguments) != 2 or not correct_invocation or arguments[1] != str(dll.resolve()):
            raise ValueError('O processo não corresponde à API QA deste checkout.')
    except OSError as error:
        raise ValueError('O processo API QA não pôde ser confirmado.') from error
