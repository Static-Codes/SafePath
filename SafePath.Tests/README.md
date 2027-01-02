# Maintainers Notes
 
The current unit test workflow is extremely contrived, compromising of 3x host machines and 6x QEMU KVM guest machines.

In the future, plans are to rework the guest setups to use docker containers or microvms (via firecracker).

Due to the number of targets, and the emulation of ARM64 targets on X64 hosts, the unit test suite takes around 15 minutes to run.

<table>
    <thead>
        <tr>
            <th>OS</th>
            <th>Arch</th>
            <th>Host</th>
            <th>Guest</th>
            <th>Notes</th>
        </tr>
    </thead>
    <tbody>
        <tr>
            <td>Windows 11 IoT</td>
            <td>x64</td>
            <td>❌</td>
            <td>✅</td>
            <td>8 VCPU, 16GB RAM (4 VCPU, 8GB RAM used by WSL)</td>
        </tr>
        <tr>
            <td>macOS 15.8</td>
            <td>x64</td>
            <td>✅</td>
            <td>❌</td>
            <td><a href="https://github.com/Static-Codes/Hac-Mini-Optiplex7050-Micro">https://github.com/Static-Codes/Hac-Mini-Optiplex7050-Micro</a></td>
        </tr>
        <tr>
            <td>macOS 26.6</td>
            <td>ARM64</td>
            <td>✅</td>
            <td>❌</td>
            <td>M1 Air (Base Config)</td>
        </tr>
        <tr>
            <td>FreeBSD 15</td>
            <td>x64</td>
            <td>❌</td>
            <td>✅</td>
            <td>4 VCPU, 8GB RAM</td>
        </tr>
        <tr>
            <td>FreeBSD 15</td>
            <td>ARM64</td>
            <td>❌</td>
            <td>✅</td>
            <td>4 VCPU, 8GB RAM</td>
        </tr>
        <tr>
            <td>Debian 13 (Glibc)</td>
            <td>ARM64</td>
            <td>❌</td>
            <td>✅</td>
            <td>4 VCPU, 8GB RAM</td>
        </tr>
        <tr>
            <td>Alpine 3.2.5 (Musl)</td>
            <td>x64</td>
            <td>❌</td>
            <td>✅</td>
            <td>4 VCPU, 8GB RAM</td>
        </tr>
        <tr>
            <td>Alpine 3.2.5 (Musl)</td>
            <td>ARM64</td>
            <td>❌</td>
            <td>✅</td>
            <td>4 VCPU, 8GB RAM</td>
        </tr>
        <tr>
            <td>WSL</td>
            <td>x64</td>
            <td>❌</td>
            <td>✅</td>
            <td>See Windows notes</td>
        </tr>
        <tr>
            <td>Linux</td>
            <td>x64</td>
            <td>✅</td>
            <td>❌</td>
            <td>Only runs if the current host is a Linux x64 machine using glibc</td>
        </tr>
    </tbody>
</table>