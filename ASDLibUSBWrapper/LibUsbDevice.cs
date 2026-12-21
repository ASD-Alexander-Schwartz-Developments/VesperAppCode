using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ASDLibUSBWrapper
{
    public partial class LibUsbDevice : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid
    {
        private string creationStackTrace;

        /// <summary>The context the device came from, kept open (reference count) until this device is released.</summary>
        private LibUsbContext? owner;

        /// <summary>
        /// Keeps <paramref name="context"/> from being exited before this device is unreferenced. Without it a finalizer
        /// could unreference the device after the context's finalizer had freed it (libusb_exit): an access violation
        /// in <c>libusb_unref_device</c> that ended the process (VesperApp tests, 2026-12-21).
        /// </summary>
        internal void KeepContextAlive(LibUsbContext? context)
        {
            if (context is null || this.owner is not null || this.IsInvalid) return;
            bool added = false;
            context.DangerousAddRef(ref added);
            if (added) this.owner = context;
        }

        internal LibUsbContext? Owner => this.owner;

        /// <inheritdoc/>
        protected override bool ReleaseHandle()
        {
            NativeImport.UnrefDevice(this.handle);
            this.owner?.DangerousRelease();
            this.owner = null;
            return true;
        }
        /// <summary>
        /// Initializes a new instance of the <see cref="LibUsbDevice"/> class.
        /// </summary>
        protected LibUsbDevice() :
                base(true)
        {
            this.creationStackTrace = Environment.StackTrace;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LibUsbDevice"/> class, specifying whether the handle is to be reliably released.
        /// </summary>
        /// <param name="ownsHandle">
        /// <see langword="true"/> to reliably release the handle during the finalization phase; <see langword="false"/> to prevent reliable release (not recommended).
        /// </param>
        protected LibUsbDevice(bool ownsHandle) :
                base(ownsHandle)
        {
            this.creationStackTrace = Environment.StackTrace;
        }

        /// <summary>
        /// Gets a value which represents a pointer or handle that has been initialized to zero.
        /// </summary>
        public static LibUsbDevice Zero
        {
            get
            {
                return LibUsbDevice.DangerousCreate(IntPtr.Zero);
            }
        }

        /// <summary>
        /// Creates a new <see cref="LibUsbDevice"/> from a <see cref="IntPtr"/>.
        /// </summary>
        /// <param name="unsafeHandle">
        /// The underlying <see cref="IntPtr"/>
        /// </param>
        /// <param name="ownsHandle">
        /// <see langword="true"/> to reliably release the handle during the finalization phase; <see langword="false"/> to prevent reliable release (not recommended).
        /// </param>
        /// <returns>
        /// </returns>
        public static LibUsbDevice DangerousCreate(IntPtr unsafeHandle, bool ownsHandle)
        {
            LibUsbDevice safeHandle = new LibUsbDevice(ownsHandle);
            safeHandle.SetHandle(unsafeHandle);
            return safeHandle;
        }

        /// <summary>
        /// Creates a new <see cref="LibUsbDevice"/> from a <see cref="IntPtr"/>.
        /// </summary>
        /// <param name="unsafeHandle">
        /// The underlying <see cref="IntPtr"/>
        /// </param>
        /// <returns>
        /// </returns>
        public static LibUsbDevice DangerousCreate(IntPtr unsafeHandle)
        {
            return LibUsbDevice.DangerousCreate(unsafeHandle, true);
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return string.Format("{0} ({1})", this.handle, "LibUsbDevice");
        }

        /// <inheritdoc/>
        public override bool Equals(object? obj)
        {
            if (obj != null && obj.GetType() == typeof(LibUsbDevice))
            {
                return ((LibUsbDevice)obj).handle.Equals(this.handle);
            }
            else
            {
                return false;
            }
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return this.handle.GetHashCode();
        }

        /// <summary>
        /// Determines whether two specified instances of <see cref="LibUsbDevice"/> are equal.
        /// </summary>
        /// <param name="value1">
        /// The first pointer or handle to compare.
        /// </param>
        /// <param name="value2">
        /// The second pointer or handle to compare.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="value1"/> equals <paramref name="value2"/>; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool operator == (LibUsbDevice? value1, LibUsbDevice? value2)
        {
            if (object.Equals(value1, null) && object.Equals(value2, null))
            {
                return true;
            }

            if (object.Equals(value1, null) || object.Equals(value2, null))
            {
                return false;
            }

            return value1.handle == value2.handle;
        }

        /// <summary>
        /// Determines whether two specified instances of <see cref="LibUsbDevice"/> are not equal.
        /// </summary>
        /// <param name="value1">
        /// The first pointer or handle to compare.
        /// </param>
        /// <param name="value2">
        /// The second pointer or handle to compare.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="value1"/> does not equal <paramref name="value2"/>; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool operator != (LibUsbDevice? value1, LibUsbDevice? value2)
        {
            if (object.Equals(value1, null) && object.Equals(value2, null))
            {
                return false;
            }

            if (object.Equals(value1, null) || object.Equals(value2, null))
            {
                return true;
            }

            return value1.handle != value2.handle;
        }
    }
}
